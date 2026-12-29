namespace EmergencyKit.Channels;

/// <summary>
/// Current state of a sent message. The optional timestamps (<see cref="TimeProvider.GetTimestamp"/> of the pipeline's
/// clock) come from events the channel saw itself; they are more exact than the moment of polling.
/// </summary>
public sealed record ChannelDeliveryState(ChannelDeliveryStatus Status, string? Error = null)
{
    public long? AcceptedAt { get; init; }

    public long? ConfirmedAt { get; init; }

    /// <summary>Arrival on the recipient's device; only known where the channel can see the recipient (lab).</summary>
    public long? ArrivedAt { get; init; }
}
