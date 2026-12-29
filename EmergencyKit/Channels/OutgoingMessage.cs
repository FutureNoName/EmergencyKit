namespace EmergencyKit.Channels;

/// <summary>
/// One message to deliver. <paramref name="Id"/> identifies the message across channels, so a late copy
/// sent by a channel's own retry queue can be recognized as a duplicate.
/// </summary>
/// <param name="Id">Identifies the message across channels.</param>
/// <param name="Recipient">Channel-specific recipient, e.g. a Delta Chat contact name or address.</param>
/// <param name="Text">Message text.</param>
public sealed record OutgoingMessage(Guid Id, string Recipient, string Text);
