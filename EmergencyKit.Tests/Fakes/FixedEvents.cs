using EmergencyKit.DeltaChat;

namespace EmergencyKit.Tests.Fakes;

internal sealed class FixedEvents : Dictionary<(int Account, int Message, MessageEventKind Kind), long>, IMessageEvents
{
    public long? FirstSeen(int accountId, int messageId, MessageEventKind kind) =>
        TryGetValue((accountId, messageId, kind), out var at) ? at : null;
}
