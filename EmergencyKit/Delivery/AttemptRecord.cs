namespace EmergencyKit.Delivery;

/// <summary>Result of trying one channel.</summary>
/// <param name="ChannelId">ID of the channel that was tried.</param>
/// <param name="Result">How the attempt ended.</param>
/// <param name="AcceptedAfter">Time until the server accepted the message.</param>
/// <param name="ConfirmedAfter">Time until the recipient confirmed the message.</param>
/// <param name="Error">Reason for a failure, if known.</param>
/// <param name="MayStillBeSent">The channel still has the message queued and may deliver it later (possible duplicate).</param>
public sealed record AttemptRecord(
    string ChannelId, AttemptResult Result, TimeSpan? AcceptedAfter, TimeSpan? ConfirmedAfter, string? Error, bool MayStillBeSent)
{
    /// <summary>Arrival at the recipient, if the channel can observe it (lab).</summary>
    public TimeSpan? ArrivedAfter { get; init; }

    /// <summary>Channel's own reference (e.g. Delta Chat message id), for following the message after the attempt.</summary>
    public string? Reference { get; init; }
}
