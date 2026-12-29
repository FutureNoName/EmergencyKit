using EmergencyKit.Analysis;

namespace EmergencyKit.Channels;

/// <summary>
/// Anything the kit can rate against the network situation: a channel that can send
/// (<see cref="IMessagingChannel"/>) or one that is only suggested to the user (<see cref="IGuidanceSource"/>).
/// </summary>
public interface ICommunicationChannel
{
    /// <summary>Stable, lower-case id, e.g. <c>deltachat</c>.</summary>
    string Id { get; }

    string DisplayName { get; }

    Task<Assessment> AssessAsync(NetworkSnapshot snapshot, CancellationToken cancellationToken);
}
