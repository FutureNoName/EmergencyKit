using System.Text.Json;
using EmergencyKit.Channels;
using EmergencyKit.Delivery;
using EmergencyKit.DeltaChat;

namespace EmergencyKit.Lab.Series;

/// <summary>Series target on a real Delta Chat accounts folder: pipeline for sending, lab channel for following.</summary>
public sealed class DeltaChatSeriesTarget(
    IDeltaChatRpc rpc, int senderAccount, string recipient, DeliveryPipeline pipeline, LabReadReceiptChannel lab, TimeProvider time) : ISeriesTarget
{
    private Dictionary<string, string?>? _original;
    private string? _current;
    private bool _applied;

    public async Task UseProxyAsync(string? proxy, CancellationToken cancellationToken)
    {
        if (_applied && string.Equals(_current, proxy, StringComparison.Ordinal))
        {
            return;
        }

        if (_original is null)
        {
            using JsonDocument response = await rpc.CallAsync("batch_get_config",
                new object?[] { senderAccount, new[] { "proxy_url", "proxy_enabled" } }, cancellationToken).ConfigureAwait(false);
            _original = response.RootElement.GetProperty("result").EnumerateObject()
                .ToDictionary(p => p.Name, p => p.Value.ValueKind == System.Text.Json.JsonValueKind.String ? p.Value.GetString() : null);
        }

        await ApplyAsync(new() { ["proxy_url"] = proxy ?? "", ["proxy_enabled"] = proxy is null ? "0" : "1" }, cancellationToken).ConfigureAwait(false);
        _current = proxy;
        _applied = true;
    }

    public async Task RestoreAsync(CancellationToken cancellationToken)
    {
        if (_original is null)
        {
            return;
        }

        await ApplyAsync(new() { ["proxy_url"] = _original.GetValueOrDefault("proxy_url") ?? "", ["proxy_enabled"] = _original.GetValueOrDefault("proxy_enabled") ?? "0" },
            cancellationToken).ConfigureAwait(false);
        _applied = false;
    }

    /// <summary>IO is restarted so open IMAP/SMTP connections are rebuilt with the new setting.</summary>
    private async Task ApplyAsync(Dictionary<string, string?> settings, CancellationToken cancellationToken)
    {
        using (await rpc.CallAsync("stop_io", new object?[] { senderAccount }, cancellationToken).ConfigureAwait(false)) { }
        using (await rpc.CallAsync("batch_set_config", new object?[] { senderAccount, settings }, cancellationToken).ConfigureAwait(false)) { }
        using (await rpc.CallAsync("start_io", new object?[] { senderAccount }, cancellationToken).ConfigureAwait(false)) { }
    }

    /// <summary>
    /// Restarts the sender's IO so every run opens fresh connections. Observed in the lab: when a rule change reset
    /// Delta Chat's idle SMTP connection, the next send waited 30 s before reconnecting, even after
    /// <c>maybe_network</c>. Without the restart that wait from one run would land in the next (control) run.
    /// </summary>
    public async Task<bool> PrepareAsync(CancellationToken cancellationToken)
    {
        using (await rpc.CallAsync("stop_io", new object?[] { senderAccount }, cancellationToken).ConfigureAwait(false)) { }
        using (await rpc.CallAsync("start_io", new object?[] { senderAccount }, cancellationToken).ConfigureAwait(false)) { }
        var start = time.GetTimestamp();
        while (time.GetElapsedTime(start) < s_connectWait)
        {
            using JsonDocument response = await rpc.CallAsync("get_connectivity", new object?[] { senderAccount }, cancellationToken).ConfigureAwait(false);
            if (response.RootElement.GetProperty("result").GetInt32() >= 4000)
            {
                return true; // DC_CONNECTIVITY_CONNECTED, see MessageStates
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), time, cancellationToken).ConfigureAwait(false);
        }

        return false;
    }

    private static readonly TimeSpan s_connectWait = TimeSpan.FromSeconds(15);

    public Task<KitReport> SendAsync(string text, DeliveryPolicy policy, CancellationToken cancellationToken) =>
        pipeline.SendAsync(new OutgoingMessage(Guid.NewGuid(), recipient, text), policy, _ => { }, cancellationToken);

    public async Task<FollowUp?> FollowAsync(KitReport report, TimeSpan timeout, TimeSpan poll, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (report.Attempts.FirstOrDefault(a => a.ChannelId == lab.Id && a.Reference is not null) is not { } record)
        {
            return null;
        }

        var attempt = new SendAttempt(record.ChannelId, record.Reference!);
        var start = time.GetTimestamp();
        // Steps the run already saw are not recovery; record only what happens from now on.
        bool acceptedSeen = record.AcceptedAfter is not null, arrivedSeen = record.ArrivedAfter is not null, confirmedSeen = record.ConfirmedAfter is not null;
        TimeSpan? accepted = null, arrived = null, confirmed = null;
        var settled = false;
        while (true)
        {
            ChannelDeliveryState state = await lab.GetStateAsync(attempt, cancellationToken).ConfigureAwait(false);
            TimeSpan now = time.GetElapsedTime(start);
            if (!acceptedSeen && state.Status is ChannelDeliveryStatus.Accepted or ChannelDeliveryStatus.Confirmed)
            {
                acceptedSeen = true;
                accepted = Since(start, state.AcceptedAt, now);
            }

            if (!arrivedSeen && state.ArrivedAt is { } at)
            {
                arrivedSeen = true;
                arrived = Since(start, at, now);
            }

            if (!confirmedSeen && state.Status == ChannelDeliveryStatus.Confirmed)
            {
                confirmedSeen = true;
                confirmed = Since(start, state.ConfirmedAt, now);
            }

            if (state.Status == ChannelDeliveryStatus.Failed || (confirmedSeen && arrivedSeen))
            {
                settled = true;
                break;
            }

            if (now >= timeout)
            {
                break;
            }

            await Task.Delay(poll, time, cancellationToken).ConfigureAwait(false);
        }

        var copies = await lab.CountCopiesAsync(attempt, cancellationToken).ConfigureAwait(false);
        return new FollowUp(accepted, arrived, confirmed, copies, settled);
    }

    /// <summary>
    /// Event time relative to the lift; null if the event was before it (the run gave up just as the step happened).
    /// </summary>
    private TimeSpan? Since(long start, long? timestamp, TimeSpan now)
    {
        if (timestamp is not { } t)
        {
            return now;
        }

        TimeSpan since = time.GetElapsedTime(start, t);
        return since < TimeSpan.Zero ? null : since;
    }
}
