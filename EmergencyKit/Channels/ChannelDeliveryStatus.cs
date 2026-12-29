namespace EmergencyKit.Channels;

public enum ChannelDeliveryStatus
{
    /// <summary>Handed to the channel, no server has accepted it yet.</summary>
    Pending,
    /// <summary>The channel gave up on the message.</summary>
    Failed,
    /// <summary>The sender's server accepted the message. Says nothing about arrival.</summary>
    Accepted,
    /// <summary>The recipient confirmed the message, e.g. with a read receipt.</summary>
    Confirmed,
}
