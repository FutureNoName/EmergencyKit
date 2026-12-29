namespace EmergencyKit.Delivery;

public enum KitOutcome
{
    /// <summary>The recipient confirmed the message.</summary>
    Confirmed,
    /// <summary>A server accepted the message, but no confirmation arrived in time (partial success).</summary>
    AcceptedUnconfirmed,
    /// <summary>No channel got the message accepted.</summary>
    NotDelivered,
}
