using EmergencyKit.Analysis;
using EmergencyKit.Channels;
using EmergencyKit.Channels.Catalog;
using EmergencyKit.Tests.Fakes;

namespace EmergencyKit.Tests.Channels;

public class GuidanceChannelTests
{
    private static NetworkSnapshot Snapshot(params (string Name, FactState State)[] facts) =>
        NetworkSnapshot.From(DateTimeOffset.UnixEpoch, facts.Select(f => new Fact(f.Name, f.State, "test")));

    private static CatalogEntry Entry(params CatalogPath[] paths) => new("briar", "Briar", "p2p", paths, ["QR code in advance"]);

    [Fact]
    public async Task BestPathWins()
    {
        var channel = new GuidanceChannel(Entry(
            new CatalogPath("Tor", [Facts.Internet, Facts.Tor]),
            new CatalogPath("Wi-Fi", [Facts.LocalNetwork])), new FakeTcp(_ => true));

        Assessment assessment = await channel.AssessAsync(Snapshot((Facts.Internet, FactState.No), (Facts.LocalNetwork, FactState.Yes)), CancellationToken.None);

        Assert.Equal(Viability.Likely, assessment.Viability);
        Assert.Contains("Path \"Tor\": internet=no, tor=not checked", assessment.Evidence);
    }

    [Fact]
    public async Task UnmeasuredFactMakesPathOnlyPossible()
    {
        var channel = new GuidanceChannel(Entry(new CatalogPath("LoRa", [Facts.LoraRadio])), new FakeTcp(_ => true));

        Assessment assessment = await channel.AssessAsync(Snapshot(), CancellationToken.None);

        Assert.Equal(Viability.Possible, assessment.Viability);
    }

    [Fact]
    public async Task MissingFactMakesEveryPathUnlikely()
    {
        var channel = new GuidanceChannel(Entry(new CatalogPath("Internet", [Facts.Internet])), new FakeTcp(_ => true));

        Assessment assessment = await channel.AssessAsync(Snapshot((Facts.Internet, FactState.No)), CancellationToken.None);

        Assert.Equal(Viability.Unlikely, assessment.Viability);
    }

    [Theory]
    [InlineData(false, Viability.Unlikely)]
    [InlineData(true, Viability.Likely)]
    public async Task EndpointFactComesFromOwnEndpoints(bool reachable, Viability expected)
    {
        var tcp = new FakeTcp(e => reachable && e.Port == 8448);
        var entry = new CatalogEntry("matrix", "Matrix", "s", [new CatalogPath("Homeserver", [Facts.Endpoint])],
            Endpoints: ["matrix.example:443", "matrix.example:8448"]);

        Assessment assessment = await new GuidanceChannel(entry, tcp).AssessAsync(Snapshot(), CancellationToken.None);

        Assert.Equal(expected, assessment.Viability);
        Assert.Equal(2, tcp.Calls.Count);
    }

    [Fact]
    public void GuidanceCarriesPrerequisites() =>
        Assert.Equal(["QR code in advance"], new GuidanceChannel(Entry(), new FakeTcp(_ => true)).Guidance.Prerequisites);
}
