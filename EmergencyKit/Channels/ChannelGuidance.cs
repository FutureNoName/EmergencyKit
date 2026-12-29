namespace EmergencyKit.Channels;

public sealed record ChannelGuidance(string Summary, IReadOnlyList<string> Prerequisites, Uri? MoreInformation);
