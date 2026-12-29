using EmailPinger.Core.Analysis;
using EmergencyKit.Analysis;
using EmergencyKit.Channels;
using EmergencyKit.Delivery;
using EmergencyKit.Lab;
using EmergencyKit.Lab.Series;
using EmergencyKit.Tests.Fakes;

namespace EmergencyKit.Tests.Lab;

public class SeriesTests
{
    private static EndpointCheck Check(int successes, FailureClass failure = FailureClass.TcpIp, int samples = 2) =>
        new("SMTP smtp.ru.lab:465", "direct", samples, successes, successes == samples ? FailureClass.None : failure, null);

    [Fact]
    public void ComparisonFollowsOonisControlTable()
    {
        Assert.Equal(new BlockingVerdict(FailureClass.None, true), SeriesSummary.Compare(Check(2), Check(0)));
        Assert.Equal(new BlockingVerdict(FailureClass.TcpIp, false), SeriesSummary.Compare(Check(0), Check(2)));
        Assert.Equal(new BlockingVerdict(FailureClass.Tls, false), SeriesSummary.Compare(Check(1, FailureClass.Tls), Check(2)));
        Assert.Equal(new BlockingVerdict(FailureClass.None, false), SeriesSummary.Compare(Check(0), Check(0)));
        Assert.Equal(new BlockingVerdict(null, null), SeriesSummary.Compare(Check(0), Check(1)));
        Assert.Equal(new BlockingVerdict(null, null), SeriesSummary.Compare(Check(0), null));
    }

    [Fact]
    public async Task RunnerAlternatesControlAndMeasurementAndCleansUp()
    {
        var time = new ManualTime();
        var lab = new RecordingLab();
        var target = new FakeTarget(lab);
        var plan = new SeriesPlan(2, [new("clean", []), new("cut", ["a-send-cut"], "socks5://127.0.0.1:25300")], Pause: 0);
        var recorded = new List<SeriesRun>();

        IReadOnlyList<SeriesRun> runs = await new SeriesRunner(target, lab, time, _ => { })
            .RunAsync(plan, "s1", run => { recorded.Add(run); return Task.CompletedTask; }, CancellationToken.None);

        Assert.Equal(6, runs.Count);
        Assert.Equal(runs, recorded);
        Assert.Equal(["clean/Measured", "cut/Control", "cut/Measured"], runs.Take(3).Select(r => $"{r.Scenario}/{r.Kind}"));
        Assert.Equal([null, "socks5://127.0.0.1:25300", null, "socks5://127.0.0.1:25300"], target.Proxies);
        Assert.True(target.Restored);
        Assert.Equal(6, target.Prepared);
        Assert.DoesNotContain("a-send-cut", lab.Active);
        Assert.All(runs.Where(r => r.Kind == RunKind.Control), r => Assert.Empty(r.Rules));

        var summary = SeriesSummary.Format(runs);
        Assert.Contains("| cut | SMTP smtp.ru.lab:465 | direct | tcp_ip ×2 | 0/2 | 0 |", summary, StringComparison.Ordinal);
        Assert.Contains("| Likely | 4 | 0 | 0 | 0 |", summary, StringComparison.Ordinal);
        Assert.Contains("| Unlikely | 0 | 0 | 0 | 2 |", summary, StringComparison.Ordinal);
        Assert.Contains("| clean | SMTP smtp.ru.lab:465 | direct | false ×2 | 2/2 | 0 |", summary, StringComparison.Ordinal);
        Assert.Contains("All control runs were delivered and confirmed", summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RulesAreSwitchedOffWhenASendThrows()
    {
        var lab = new RecordingLab();
        var target = new FakeTarget(lab) { Throw = true };
        var plan = new SeriesPlan(1, [new("cut", ["a-send-cut"])], Control: false, Pause: 0);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new SeriesRunner(target, lab, new ManualTime(), _ => { }).RunAsync(plan, "s", _ => Task.CompletedTask, CancellationToken.None));

        Assert.Empty(lab.Active);
        Assert.True(target.Restored);
    }

    [Fact]
    public async Task PlanIsValidated()
    {
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, """{ "repetitions": 0, "scenarios": [ { "label": "x", "rules": [] } ] }""");
            await Assert.ThrowsAsync<InvalidDataException>(() => SeriesPlan.LoadAsync(path, CancellationToken.None));

            await File.WriteAllTextAsync(path, """{ "repetitions": 3, "drainTimeout": 60, "scenarios": [ { "label": "x", "rules": ["r"], "proxy": "socks5://127.0.0.1:1" } ] }""");
            SeriesPlan plan = await SeriesPlan.LoadAsync(path, CancellationToken.None);
            Assert.Equal((3, 60d, "r"), (plan.Repetitions, plan.DrainTimeout, plan.Scenarios[0].Rules[0]));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed class RecordingLab : ILabControl
    {
        public HashSet<string> Active { get; } = [];

        public Task SetAsync(string ruleId, bool enabled, CancellationToken cancellationToken)
        {
            if (enabled)
            {
                Active.Add(ruleId);
            }
            else
            {
                Active.Remove(ruleId);
            }

            return Task.CompletedTask;
        }
    }

    /// <summary>Delivers when no rule is active; with a rule the SMTP check fails at TCP and nothing is tried.</summary>
    private sealed class FakeTarget(RecordingLab lab) : ISeriesTarget
    {
        public List<string?> Proxies { get; } = [];

        public bool Restored { get; private set; }

        public bool Throw { get; init; }

        public Task UseProxyAsync(string? proxy, CancellationToken cancellationToken)
        {
            Proxies.Add(proxy);
            return Task.CompletedTask;
        }

        public int Prepared { get; private set; }

        public Task<bool> PrepareAsync(CancellationToken cancellationToken)
        {
            Prepared++;
            return Task.FromResult(true);
        }

        public Task RestoreAsync(CancellationToken cancellationToken)
        {
            Restored = true;
            return Task.CompletedTask;
        }

        public Task<KitReport> SendAsync(string text, DeliveryPolicy policy, CancellationToken cancellationToken)
        {
            if (Throw)
            {
                throw new InvalidOperationException("RPC weg");
            }

            var blocked = lab.Active.Count > 0;
            var check = new EndpointCheck("SMTP smtp.ru.lab:465", "direct", 2, blocked ? 0 : 2, blocked ? FailureClass.TcpIp : FailureClass.None, blocked ? null : 4);
            var assessment = new Assessment("deltachat", "Delta Chat", blocked ? Viability.Unlikely : Viability.Likely, []) { Checks = [check] };
            AttemptRecord[] attempts = blocked ? [] :
                [new AttemptRecord("deltachat", AttemptResult.Confirmed, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), null, false) { Reference = "5" }];
            return Task.FromResult(new KitReport(Guid.NewGuid(), NetworkSnapshot.From(DateTimeOffset.UnixEpoch, []), [assessment], attempts,
                blocked ? KitOutcome.NotDelivered : KitOutcome.Confirmed, []));
        }

        public Task<FollowUp?> FollowAsync(KitReport report, TimeSpan timeout, TimeSpan poll, CancellationToken cancellationToken) =>
            Task.FromResult<FollowUp?>(report.Attempts.Count == 0 ? null : new FollowUp(null, null, null, 1, true));
    }
}
