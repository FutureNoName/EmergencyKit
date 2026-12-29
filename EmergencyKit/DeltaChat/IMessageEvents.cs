namespace EmergencyKit.DeltaChat;

/// <summary>When a message event was first seen, as a <see cref="TimeProvider.GetTimestamp"/> value.</summary>
public interface IMessageEvents
{
    long? FirstSeen(int accountId, int messageId, MessageEventKind kind);
}
