namespace EmergencyKit.Channels;

/// <summary>A channel the kit can send with. The pipeline polls <see cref="GetStateAsync"/> and applies the deadlines.</summary>
public interface IMessagingChannel : ICommunicationChannel
{
    Task<SendAttempt> SendAsync(OutgoingMessage message, CancellationToken cancellationToken);

    Task<ChannelDeliveryState> GetStateAsync(SendAttempt attempt, CancellationToken cancellationToken);
}
