namespace EmergencyKit.Delivery;

/// <summary>Deadlines for one attempt.</summary>
/// <param name="AcceptTimeout">How long a channel may take until its server accepts the message.</param>
/// <param name="ConfirmTimeout">How long to wait for the recipient's confirmation after acceptance.</param>
/// <param name="PollInterval">Time between two state checks.</param>
public sealed record DeliveryPolicy(TimeSpan AcceptTimeout, TimeSpan ConfirmTimeout, TimeSpan PollInterval);
