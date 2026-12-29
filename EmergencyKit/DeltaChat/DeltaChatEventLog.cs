using System.Collections.Concurrent;
using System.Text.Json;

namespace EmergencyKit.DeltaChat;

/// <summary>
/// Reads Delta Chat's event stream (<c>get_next_event</c>) in the background and keeps the first time of each
/// message event. Polling <c>get_message</c> only sees a state change at the next poll; the event arrives right
/// when the core notices it, so measured times no longer depend on the poll interval.
/// Must be the only consumer of <c>get_next_event</c> in the process.
/// </summary>
public sealed class DeltaChatEventLog : IMessageEvents, IAsyncDisposable
{
    private readonly IDeltaChatRpc _rpc;
    private readonly TimeProvider _time;
    private readonly ConcurrentDictionary<(int Account, int Message, MessageEventKind Kind), long> _seen = new();
    private readonly CancellationTokenSource _stop = new();
    private Task _loop = Task.CompletedTask;

    public DeltaChatEventLog(IDeltaChatRpc rpc, TimeProvider time)
    {
        _rpc = rpc ?? throw new ArgumentNullException(nameof(rpc));
        _time = time ?? throw new ArgumentNullException(nameof(time));
    }

    /// <summary>Error that ended the background loop, if any; events after it are missing.</summary>
    public Exception? Fault { get; private set; }

    public void Start()
    {
        if (!_loop.IsCompleted)
        {
            return;
        }

        _loop = Task.Run(() => RunAsync(_stop.Token));
    }

    public long? FirstSeen(int accountId, int messageId, MessageEventKind kind) =>
        _seen.TryGetValue((accountId, messageId, kind), out var at) ? at : null;

    /// <summary>Records one <c>get_next_event</c> result: <c>{ contextId, event: { kind, msgId, ... } }</c>.</summary>
    internal void Record(JsonElement result)
    {
        if (result.ValueKind != JsonValueKind.Object ||
            !result.TryGetProperty("contextId", out JsonElement context) || context.ValueKind != JsonValueKind.Number ||
            !result.TryGetProperty("event", out JsonElement evt) || evt.ValueKind != JsonValueKind.Object ||
            !evt.TryGetProperty("kind", out JsonElement kindElement) || kindElement.ValueKind != JsonValueKind.String ||
            !evt.TryGetProperty("msgId", out JsonElement msg) || msg.ValueKind != JsonValueKind.Number)
        {
            return;
        }

        MessageEventKind? kind = kindElement.GetString() switch
        {
            "MsgDelivered" => MessageEventKind.Delivered,
            "MsgRead" => MessageEventKind.Read,
            "MsgFailed" => MessageEventKind.Failed,
            "IncomingMsg" => MessageEventKind.Incoming,
            _ => null,
        };
        if (kind is { } k)
        {
            _seen.TryAdd((context.GetInt32(), msg.GetInt32(), k), _time.GetTimestamp());
        }
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                using JsonDocument response = await _rpc.CallAsync("get_next_event", Array.Empty<object?>(), cancellationToken).ConfigureAwait(false);
                if (response.RootElement.TryGetProperty("result", out JsonElement result))
                {
                    Record(result);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (InvalidOperationException ex)
        {
            // RPC server gone or event call rejected; the channels fall back to the polling time.
            Fault = ex;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _loop.ConfigureAwait(false);
        _stop.Dispose();
    }
}
