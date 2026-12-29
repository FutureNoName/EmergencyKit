using EmergencyKit.Channels;

namespace EmergencyKit.Delivery;

/// <summary>A channel the user could try by hand, with the reason it is considered possible.</summary>
public sealed record Suggestion(Assessment Assessment, ChannelGuidance? Guidance);
