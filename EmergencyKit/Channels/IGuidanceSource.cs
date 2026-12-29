namespace EmergencyKit.Channels;

/// <summary>A channel the kit cannot send with but can recommend, with instructions for the user.</summary>
public interface IGuidanceSource
{
    ChannelGuidance Guidance { get; }
}
