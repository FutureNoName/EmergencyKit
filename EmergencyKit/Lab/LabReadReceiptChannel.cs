using System.Text.Json;
using EmergencyKit.Analysis;
using EmergencyKit.Channels;
using EmergencyKit.DeltaChat;

namespace EmergencyKit.Lab;

/// <summary>
/// Lab only: plays the reader. Wraps a Delta Chat channel, tags the outgoing text and, as soon as the message
/// arrives at the receiver account in the same accounts folder, marks it as seen. Delta Chat then sends a read
/// receipt, so the "confirmed" stage of the pipeline can be measured without a person. The arrival time comes
/// from the receiver's <c>IncomingMsg</c> event if an event log is given, otherwise from the poll that found it.
/// </summary>
public sealed class LabReadReceiptChannel(
    IMessagingChannel inner, IDeltaChatRpc rpc, int receiverAccount, TimeProvider? time = null, IMessageEvents? events = null) : IMessagingChannel
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly Dictionary<string, long> _arrived = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _tags = new(StringComparer.Ordinal);

    public string Id => inner.Id;

    public string DisplayName => inner.DisplayName;

    public Task<Assessment> AssessAsync(NetworkSnapshot snapshot, CancellationToken cancellationToken) =>
        inner.AssessAsync(snapshot, cancellationToken);

    public async Task<SendAttempt> SendAsync(OutgoingMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        using (await rpc.CallAsync("start_io", new object?[] { receiverAccount }, cancellationToken).ConfigureAwait(false)) { }
        var tag = $"[ek {message.Id:N}]";
        SendAttempt attempt = await inner.SendAsync(message with { Text = $"{message.Text} {tag}" }, cancellationToken).ConfigureAwait(false);
        _tags[attempt.Reference] = tag;
        return attempt;
    }

    public async Task<ChannelDeliveryState> GetStateAsync(SendAttempt attempt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        if (!_arrived.ContainsKey(attempt.Reference) && _tags.ContainsKey(attempt.Reference))
        {
            var ids = await FindAsync(attempt, cancellationToken).ConfigureAwait(false);
            if (ids.Length > 0)
            {
                using (await rpc.CallAsync("markseen_msgs", new object?[] { receiverAccount, ids }, cancellationToken).ConfigureAwait(false)) { }
                var at = ids.Min(id => events?.FirstSeen(receiverAccount, id, MessageEventKind.Incoming)) ?? _time.GetTimestamp();
                _arrived[attempt.Reference] = at;
            }
        }

        ChannelDeliveryState state = await inner.GetStateAsync(attempt, cancellationToken).ConfigureAwait(false);
        return _arrived.TryGetValue(attempt.Reference, out var arrived) ? state with { ArrivedAt = arrived } : state;
    }

    /// <summary>How often the tagged message exists at the receiver; more than one means a duplicate delivery.</summary>
    public async Task<int> CountCopiesAsync(SendAttempt attempt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        return (await FindAsync(attempt, cancellationToken).ConfigureAwait(false)).Length;
    }

    private async Task<int[]> FindAsync(SendAttempt attempt, CancellationToken cancellationToken)
    {
        if (!_tags.TryGetValue(attempt.Reference, out var tag))
        {
            return [];
        }

        using JsonDocument found = await rpc.CallAsync("search_messages", new object?[] { receiverAccount, tag, null }, cancellationToken).ConfigureAwait(false);
        return [.. found.RootElement.GetProperty("result").EnumerateArray().Select(e => e.GetInt32())];
    }
}
