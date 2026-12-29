namespace EmergencyKit.Channels;

/// <summary>Handle returned by a channel; <paramref name="Reference"/> is the channel's own message id.</summary>
public sealed record SendAttempt(string ChannelId, string Reference);
