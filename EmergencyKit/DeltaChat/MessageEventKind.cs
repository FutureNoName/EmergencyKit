namespace EmergencyKit.DeltaChat;

/// <summary>Message events of Delta Chat that the evaluation needs a time for.</summary>
public enum MessageEventKind
{
    /// <summary><c>MsgDelivered</c>: the relay accepted an outgoing message.</summary>
    Delivered,

    /// <summary><c>MsgRead</c>: a read receipt (MDN) for an outgoing message arrived.</summary>
    Read,

    /// <summary><c>MsgFailed</c>: Delta Chat gave up sending.</summary>
    Failed,

    /// <summary><c>IncomingMsg</c>: a message arrived on this account.</summary>
    Incoming,
}
