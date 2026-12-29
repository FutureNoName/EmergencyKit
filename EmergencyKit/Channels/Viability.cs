namespace EmergencyKit.Channels;

/// <summary>How promising a channel is under the measured network situation. Ordered: higher is better.</summary>
public enum Viability
{
    /// <summary>A requirement is measurably missing; the channel is not tried.</summary>
    Unlikely,
    /// <summary>Nothing rules the channel out, but not everything could be checked in advance.</summary>
    Possible,
    /// <summary>All checks the channel can make in advance succeeded.</summary>
    Likely,
}
