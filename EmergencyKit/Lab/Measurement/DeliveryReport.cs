namespace EmergencyKit.Lab.Measurement;

public sealed record DeliveryReport(
    string Label,
    string Token,
    int MessageId,
    DeliveryOutcome Outcome,
    TimeSpan? AcceptedAfter,
    TimeSpan? ReceivedAfter,
    string? Error,
    IReadOnlyList<DeliveryEvent> Events)
{
    public int ExitCode => Outcome switch
    {
        DeliveryOutcome.Delivered => 0,
        DeliveryOutcome.Failed => 1,
        _ => 2,
    };
}
