using EmergencyKit.Analysis;
using EmergencyKit.Channels;

namespace EmergencyKit.Tests.Fakes;

/// <summary>Messaging channel whose states are scripted; every state poll advances the clock by <see cref="Step"/>.</summary>
internal sealed class ScriptedChannel(string id, Viability viability, ManualTime time, params ChannelDeliveryStatus[] states) : IMessagingChannel
{
    private int _poll;

    public string Id => id;

    public string DisplayName => id;

    public TimeSpan Step { get; init; } = TimeSpan.FromSeconds(1);

    public Exception? SendFailure { get; init; }

    public Exception? AssessFailure { get; init; }

    /// <summary>Optional event timestamps per poll (same index as the states).</summary>
    public IReadOnlyList<(long? Accepted, long? Confirmed, long? Arrived)>? Times { get; init; }

    public int Sent { get; private set; }

    public Task<Assessment> AssessAsync(NetworkSnapshot snapshot, CancellationToken cancellationToken) =>
        AssessFailure is { } ex ? Task.FromException<Assessment>(ex) : Task.FromResult(new Assessment(id, id, viability, []));

    public Task<SendAttempt> SendAsync(OutgoingMessage message, CancellationToken cancellationToken)
    {
        if (SendFailure is { } ex)
        {
            return Task.FromException<SendAttempt>(ex);
        }

        Sent++;
        return Task.FromResult(new SendAttempt(id, "1"));
    }

    public Task<ChannelDeliveryState> GetStateAsync(SendAttempt attempt, CancellationToken cancellationToken)
    {
        time.Advance(Step);
        var index = Math.Min(_poll++, states.Length - 1);
        ChannelDeliveryStatus status = states[index];
        (long? Accepted, long? Confirmed, long? Arrived) times = Times is { } t ? t[Math.Min(index, t.Count - 1)] : default;
        return Task.FromResult(new ChannelDeliveryState(status, status == ChannelDeliveryStatus.Failed ? "broken" : null)
        {
            AcceptedAt = times.Accepted,
            ConfirmedAt = times.Confirmed,
            ArrivedAt = times.Arrived,
        });
    }
}
