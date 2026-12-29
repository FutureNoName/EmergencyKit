using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace EmergencyKit.DeltaChat;

/// <summary>
/// JSON-RPC over the server's stdin/stdout. One reader task assigns responses to their request id, so several
/// calls may run at the same time (needed for the long-polling <c>get_next_event</c>).
/// </summary>
public sealed class DeltaChatRpcProcess : IDeltaChatRpc, IAsyncDisposable
{
    private readonly Process _process;
    private readonly StreamWriter _writer;
    private readonly StreamReader _reader;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly ConcurrentDictionary<int, TaskCompletionSource<JsonDocument>> _pending = new();
    private readonly Task _readLoop;
    private int _nextRequestId;

    public DeltaChatRpcProcess(string serverPath)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = serverPath,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            // The server speaks UTF-8. Windows would otherwise use the console code page and garble umlauts in names.
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            CreateNoWindow = true
        };

        try
        {
            _process = Process.Start(startInfo)
                ?? throw new InvalidOperationException(
                    "deltachat-rpc-server could not be started.");
        }
        catch (Win32Exception ex)
        {
            throw new InvalidOperationException(
                $"The Delta Chat server \"{serverPath}\" could not be started. " +
                $"Pass its folder with --server-folder or set {DeltaChatServerPath.EnvironmentVariable}.", ex);
        }

        _writer = _process.StandardInput;
        _writer.AutoFlush = true;
        _reader = _process.StandardOutput;

        _ = Task.Run(ReadErrorsAsync);
        _readLoop = Task.Run(ReadResponsesAsync);
    }

    public async Task<int> SendTextMessageToContactAsync(int accountId, int contactId, string text)
    {
        using JsonDocument chatResponse = await CallAsync(
        "create_chat_by_contact_id",
        new object[] { accountId, contactId });

        var chatId = chatResponse.RootElement
            .GetProperty("result")
            .GetInt32();

        // Send the text using the explicitly specified account.
        using JsonDocument sendResponse = await CallAsync(
            "misc_send_text_message",
            new object[] { accountId, chatId, text });

        return sendResponse.RootElement
            .GetProperty("result")
            .GetInt32();
    }

    public async Task WaitUntilMessagesSentAsync(
        int accountId,
        IEnumerable<int> messageIds,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        var pending = new HashSet<int>(messageIds);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        timeoutCts.CancelAfter(timeout);
        CancellationToken token = timeoutCts.Token;

        try
        {
            while (pending.Count > 0)
            {
                foreach (var messageId in pending.ToArray())
                {
                    using JsonDocument response = await CallAsync(
                        "get_message",
                        new object[] { accountId, messageId },
                        token);

                    JsonElement message = response.RootElement.GetProperty("result");
                    var state = message.GetProperty("state").GetInt32();

                    switch (state)
                    {
                        case 26: // OUT_DELIVERED: sent
                        case 28: // OUT_MDN_RCVD: sent and read receipt received
                            pending.Remove(messageId);
                            break;

                        case 24: // OUT_FAILED
                            var error =
                                message.TryGetProperty("error", out JsonElement errorElement)
                                && errorElement.ValueKind == JsonValueKind.String
                                    ? errorElement.GetString()
                                    : "No error details available.";

                            throw new InvalidOperationException(
                                $"Message {messageId} could not be sent: {error}");
                    }
                }

                if (pending.Count > 0)
                {
                    await Task.Delay(
                        TimeSpan.FromMilliseconds(500),
                        token);
                }
            }
        }
        catch (OperationCanceledException)
            when (!cancellationToken.IsCancellationRequested
                  && timeoutCts.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"Sending did not finish within {timeout}. " +
                $"Messages not confirmed sent: {string.Join(", ", pending)}");
        }
    }

    public async Task<JsonDocument> CallAsync(
        string method,
        object? arguments = null,
        CancellationToken cancellationToken = default)
    {
        var id = Interlocked.Increment(ref _nextRequestId);
        var response = new TaskCompletionSource<JsonDocument>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = response;
        try
        {
            if (_readLoop.IsCompleted)
            {
                throw new InvalidOperationException("The Delta Chat RPC server stopped unexpectedly.");
            }

            var json = JsonSerializer.Serialize(new { jsonrpc = "2.0", id, method, @params = arguments });
            await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                await _writer.WriteLineAsync(json.AsMemory(), cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _writeLock.Release();
            }

            return await response.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            // A late answer to a cancelled call finds no entry and is dropped.
            _pending.TryRemove(id, out _);
        }
    }

    private async Task ReadResponsesAsync()
    {
        try
        {
            while (await _reader.ReadLineAsync().ConfigureAwait(false) is { } line)
            {
                using var received = JsonDocument.Parse(line);
                JsonElement root = received.RootElement;
                if (!root.TryGetProperty("id", out JsonElement responseId) || responseId.ValueKind != JsonValueKind.Number ||
                    !_pending.TryRemove(responseId.GetInt32(), out TaskCompletionSource<JsonDocument>? waiting))
                {
                    continue;
                }

                if (root.TryGetProperty("error", out JsonElement error))
                {
                    waiting.TrySetException(new InvalidOperationException($"Delta Chat RPC error: {error.GetRawText()}"));
                }
                else
                {
                    waiting.TrySetResult(JsonDocument.Parse(root.GetRawText()));
                }
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or ObjectDisposedException)
        {
            // Treated like the end of the stream.
        }

        foreach (var id in _pending.Keys)
        {
            if (_pending.TryRemove(id, out TaskCompletionSource<JsonDocument>? waiting))
            {
                waiting.TrySetException(new InvalidOperationException("The Delta Chat RPC server stopped unexpectedly."));
            }
        }
    }

    private async Task ReadErrorsAsync()
    {
        while (!_process.HasExited)
        {
            var line = await _process.StandardError.ReadLineAsync();

            if (line is null)
            {
                break;
            }

            await Console.Error.WriteLineAsync($"[deltachat-rpc-server] {line}").ConfigureAwait(false);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _writer.Close();

        if (!_process.HasExited)
        {
            _process.Kill(entireProcessTree: true);
        }

        await _process.WaitForExitAsync();
        await _readLoop.ConfigureAwait(false);
        _process.Dispose();
        _writeLock.Dispose();
    }
}
