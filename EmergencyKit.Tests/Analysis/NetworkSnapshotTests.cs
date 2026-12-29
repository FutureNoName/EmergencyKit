using EmergencyKit.Analysis;
using EmergencyKit.Tests.Fakes;

namespace EmergencyKit.Tests.Analysis;

public class NetworkSnapshotTests
{
    [Theory]
    [InlineData(FactState.Yes, FactState.No, FactState.Yes)]
    [InlineData(FactState.No, FactState.Unknown, FactState.No)]
    [InlineData(FactState.Unknown, FactState.Unknown, FactState.Unknown)]
    public void MergesFactsReportedTwice(FactState first, FactState second, FactState expected)
    {
        var snapshot = NetworkSnapshot.From(DateTimeOffset.UnixEpoch,
            [new Fact(Facts.Internet, first, "a"), new Fact(Facts.Internet, second, "b")]);

        Assert.Equal(expected, snapshot[Facts.Internet]);
        Assert.Equal("a; b", snapshot.Facts[Facts.Internet].Evidence);
    }

    [Fact]
    public void MissingFactIsUnknown() =>
        Assert.Equal(FactState.Unknown, NetworkSnapshot.From(DateTimeOffset.UnixEpoch, [])[Facts.Tor]);

    [Fact]
    public async Task FailingCheckBecomesUnknownFactInsteadOfException()
    {
        var analyzer = new NetworkAnalyzer([new ThrowingCheck(), new FixedCheck(new Fact(Facts.Dns, FactState.Yes, "ok"))], new ManualTime());

        NetworkSnapshot snapshot = await analyzer.RunAsync(CancellationToken.None);

        Assert.Equal(FactState.Yes, snapshot[Facts.Dns]);
        Assert.Contains("broken", snapshot.Facts["check-error"].Evidence);
    }

    private sealed class ThrowingCheck : INetworkCheck
    {
        public Task<IReadOnlyList<Fact>> RunAsync(CancellationToken cancellationToken) => throw new InvalidOperationException("broken");
    }
}
