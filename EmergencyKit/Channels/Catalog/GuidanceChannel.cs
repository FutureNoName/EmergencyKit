using System.Net;
using EmergencyKit.Analysis;

namespace EmergencyKit.Channels.Catalog;

/// <summary>
/// A catalog entry as a channel: rated like any other channel, but never sends. The pipeline lists it as an
/// option when no messaging channel confirmed the message.
/// </summary>
public sealed class GuidanceChannel(CatalogEntry entry, ITcpReachability tcp) : ICommunicationChannel, IGuidanceSource
{
    public string Id => entry.Id;

    public string DisplayName => entry.DisplayName;

    public ChannelGuidance Guidance => new(entry.Summary, entry.Prerequisites ?? [], entry.MoreInformation);

    public async Task<Assessment> AssessAsync(NetworkSnapshot snapshot, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var evidence = new List<string>();
        FactState endpoint = FactState.Unknown;
        if (entry.Endpoints is { Count: > 0 } endpoints)
        {
            endpoint = FactState.No;
            foreach (DnsEndPoint target in endpoints.Select(TcpReachability.Parse))
            {
                TcpResult result = await tcp.ConnectAsync(target, cancellationToken).ConfigureAwait(false);
                evidence.Add(result.Describe(target));
                if (result.Connected)
                {
                    endpoint = FactState.Yes;
                    break;
                }
            }
        }

        Viability best = Viability.Unlikely;
        foreach (CatalogPath path in entry.Paths)
        {
            var states = path.Requires.Select(fact => (fact, state: fact == Facts.Endpoint ? endpoint : snapshot[fact])).ToList();
            Viability viability = states.Any(s => s.state == FactState.No) ? Viability.Unlikely
                : states.All(s => s.state == FactState.Yes) ? Viability.Likely : Viability.Possible;
            evidence.Add($"Path \"{path.Name}\": {string.Join(", ", states.Select(s => $"{s.fact}={Describe(s.state)}"))}");
            if (viability > best)
            {
                best = viability;
            }
        }

        return new Assessment(Id, DisplayName, best, evidence);
    }

    private static string Describe(FactState state) => state switch
    {
        FactState.Yes => "yes",
        FactState.No => "no",
        _ => "not checked",
    };
}
