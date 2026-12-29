namespace EmergencyKit.Channels;

/// <summary>Result of <see cref="ICommunicationChannel.AssessAsync"/>; <paramref name="Evidence"/> explains the rating.</summary>
public sealed record Assessment(string ChannelId, string DisplayName, Viability Viability, IReadOnlyList<string> Evidence)
{
    /// <summary>Machine-readable server checks behind the rating, for the evaluation. Empty if the channel checks no servers.</summary>
    public IReadOnlyList<EndpointCheck> Checks { get; init; } = [];
}
