namespace EmergencyKit.Lab.Measurement;

public enum DeliveryOutcome
{
    /// <summary>Server accepted the message and, if a receiver account was given, it arrived there.</summary>
    Delivered,
    /// <summary>Delta Chat marked the message as failed (state 24).</summary>
    Failed,
    /// <summary>The timeout elapsed before the expected end state was observed.</summary>
    TimedOut,
}
