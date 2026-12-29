using System.Globalization;
using System.Text.Json;
using EmergencyKit.DeltaChat;

namespace EmergencyKit.Lab.Measurement;

/// <summary>
/// Sends one uniquely tagged message from the sender account, optionally through a local lab proxy,
/// and polls Delta Chat until the message is accepted/received, fails, or the timeout elapses.
/// </summary>
/// <remarks>
/// The RPC wrapper reads responses sequentially, so all calls here are awaited one after another.
/// </remarks>
public sealed class DeliveryTest(IDeltaChatRpc rpc, TimeProvider time)
{
    private const string ProxyUrlKey = "proxy_url";
    private const string ProxyEnabledKey = "proxy_enabled";

    public async Task<DeliveryReport> RunAsync(DeliveryTestOptions options, Action<string> log, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(log);

        var sender = options.SenderAccount;
        var contactId = await ContactResolver.ResolveAsync(rpc, sender, options.Contact, cancellationToken);
        ProxySettings? previous = null;
        ProxySettings? previousReceiver = null;

        try
        {
            if (options.ProxyUrl is { } proxy)
            {
                previous = await ReadProxyAsync(sender, cancellationToken);
                var url = proxy.GetLeftPart(UriPartial.Authority); // Delta Chat expects no trailing slash.
                await ApplyProxyAsync(sender, new ProxySettings(url, "1"), cancellationToken);
                log($"Sender account {sender} now uses the proxy {url}.");
            }
            else
            {
                await InvokeAsync("start_io", [sender], cancellationToken);
            }

            if (options.ReceiverAccount is { } receiver)
            {
                if (options.ReceiverProxyUrl is { } receiverProxy)
                {
                    previousReceiver = await ReadProxyAsync(receiver, cancellationToken);
                    var url = receiverProxy.GetLeftPart(UriPartial.Authority);
                    await ApplyProxyAsync(receiver, new ProxySettings(url, "1"), cancellationToken);
                    log($"Recipient account {receiver} now uses the proxy {url}.");
                }
                else
                {
                    await InvokeAsync("start_io", [receiver], cancellationToken);
                }
            }

            await WaitForConnectionAsync(sender, options, log, cancellationToken);
            return await SendAndObserveAsync(options, contactId, log, cancellationToken);
        }
        finally
        {
            if (previous is not null && !options.KeepProxy)
            {
                // Not cancellable: leaving the account pointed at a stopped lab proxy would break normal use.
                await ApplyProxyAsync(sender, previous, CancellationToken.None);
                log("Restored the sender's previous proxy settings.");
            }

            if (previousReceiver is not null && options.ReceiverAccount is { } receiver && !options.KeepProxy)
            {
                await ApplyProxyAsync(receiver, previousReceiver, CancellationToken.None);
                log("Restored the recipient's previous proxy settings.");
            }
        }
    }

    private async Task<DeliveryReport> SendAndObserveAsync(
        DeliveryTestOptions options, int contactId, Action<string> log, CancellationToken cancellationToken)
    {
        var sender = options.SenderAccount;
        var token = "mnl-" + Guid.NewGuid().ToString("N")[..12];
        var text = string.Create(CultureInfo.InvariantCulture,
            $"[MailNetworkLab {options.Label}] {token} {time.GetUtcNow():yyyy-MM-dd HH:mm:ss}Z");

        var chatId = await CallIntAsync("create_chat_by_contact_id", [sender, contactId], cancellationToken);
        var start = time.GetTimestamp();
        var messageId = await CallIntAsync("misc_send_text_message", [sender, chatId, text], cancellationToken);
        log($"Message {messageId} handed over: \"{text}\"");

        var timeline = new DeliveryTimeline(options.ReceiverAccount is not null);
        while (!timeline.IsComplete && time.GetElapsedTime(start) < options.Timeout)
        {
            using (JsonDocument message = await CallAsync("get_message", [sender, messageId], cancellationToken))
            {
                JsonElement result = message.RootElement.GetProperty("result");
                var error = result.TryGetProperty("error", out JsonElement e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
                timeline.ObserveState(time.GetElapsedTime(start), result.GetProperty("state").GetInt32(), error);
            }

            timeline.ObserveConnectivity(time.GetElapsedTime(start), await CallIntAsync("get_connectivity", [sender], cancellationToken));

            if (options.ReceiverAccount is { } receiver && timeline.ReceivedAfter is null)
            {
                using JsonDocument found = await CallAsync("search_messages", [receiver, token, null], cancellationToken);
                if (found.RootElement.GetProperty("result").GetArrayLength() > 0)
                {
                    timeline.ObserveArrival(time.GetElapsedTime(start));
                }
            }

            if (!timeline.IsComplete)
            {
                await Task.Delay(options.PollInterval, time, cancellationToken);
            }
        }

        return timeline.ToReport(options.Label, token, messageId);
    }

    /// <summary>Gives Delta Chat a moment to (re)connect so the baseline does not include connection setup.</summary>
    private async Task WaitForConnectionAsync(int sender, DeliveryTestOptions options, Action<string> log, CancellationToken cancellationToken)
    {
        if (options.ConnectWait == TimeSpan.Zero)
        {
            return;
        }

        var start = time.GetTimestamp();
        int connectivity;
        do
        {
            connectivity = await CallIntAsync("get_connectivity", [sender], cancellationToken);
            if (connectivity >= 4000)
            {
                break;
            }

            await Task.Delay(options.PollInterval, time, cancellationToken);
        }
        while (time.GetElapsedTime(start) < options.ConnectWait);

        log($"Connection before sending: {MessageStates.DescribeConnectivity(connectivity)}.");
    }

    private async Task<ProxySettings> ReadProxyAsync(int account, CancellationToken cancellationToken) =>
        new(await GetConfigAsync(account, ProxyUrlKey, cancellationToken),
            await GetConfigAsync(account, ProxyEnabledKey, cancellationToken));

    /// <summary>IO is restarted so already open IMAP/SMTP connections are rebuilt with the new settings.</summary>
    private async Task ApplyProxyAsync(int account, ProxySettings settings, CancellationToken cancellationToken)
    {
        await InvokeAsync("stop_io", [account], cancellationToken);
        await InvokeAsync("set_config", [account, ProxyUrlKey, settings.Url], cancellationToken);
        await InvokeAsync("set_config", [account, ProxyEnabledKey, settings.Enabled], cancellationToken);
        await InvokeAsync("start_io", [account], cancellationToken);
    }

    private async Task<string?> GetConfigAsync(int account, string key, CancellationToken cancellationToken)
    {
        using JsonDocument response = await CallAsync("get_config", [account, key], cancellationToken);
        JsonElement result = response.RootElement.GetProperty("result");
        return result.ValueKind == JsonValueKind.String ? result.GetString() : null;
    }

    private async Task<int> CallIntAsync(string method, object?[] parameters, CancellationToken cancellationToken)
    {
        using JsonDocument response = await CallAsync(method, parameters, cancellationToken);
        return response.RootElement.GetProperty("result").GetInt32();
    }

    private Task<JsonDocument> CallAsync(string method, object?[] parameters, CancellationToken cancellationToken) =>
        rpc.CallAsync(method, parameters, cancellationToken);

    /// <summary>Calls a method whose result is not needed.</summary>
    private async Task InvokeAsync(string method, object?[] parameters, CancellationToken cancellationToken)
    {
        using JsonDocument _ = await rpc.CallAsync(method, parameters, cancellationToken);
    }

    private sealed record ProxySettings(string? Url, string? Enabled);
}
