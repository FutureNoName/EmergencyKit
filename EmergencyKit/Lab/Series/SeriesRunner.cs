using EmergencyKit.Delivery;

namespace EmergencyKit.Lab.Series;

/// <summary>
/// Runs a <see cref="SeriesPlan"/>: per repetition and scenario a control run (rules off) and a measured run
/// (rules on), then lifts the rules and follows late messages. Each run is recorded
/// as soon as it is complete, so an aborted series keeps what was measured. Rules are always switched off again.
/// </summary>
public sealed class SeriesRunner(ISeriesTarget target, ILabControl lab, TimeProvider time, Action<string> log)
{
    public async Task<IReadOnlyList<SeriesRun>> RunAsync(
        SeriesPlan plan, string series, Func<SeriesRun, Task> record, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(record);
        var policy = new DeliveryPolicy(TimeSpan.FromSeconds(plan.AcceptTimeout), TimeSpan.FromSeconds(plan.ConfirmTimeout),
            TimeSpan.FromMilliseconds(plan.PollMs));
        var runs = new List<SeriesRun>();
        var allRules = plan.Scenarios.SelectMany(s => s.Rules).Distinct(StringComparer.Ordinal).ToList();
        try
        {
            await SetAsync(allRules, false, CancellationToken.None).ConfigureAwait(false);
            for (var repetition = 1; repetition <= plan.Repetitions; repetition++)
            {
                foreach (SeriesScenario scenario in plan.Scenarios)
                {
                    await target.UseProxyAsync(scenario.Proxy, cancellationToken).ConfigureAwait(false);
                    if (plan.Control && scenario.Rules.Count > 0)
                    {
                        runs.Add(await RunOnceAsync(plan, policy, series, scenario, repetition, RunKind.Control, record, cancellationToken).ConfigureAwait(false));
                    }

                    runs.Add(await RunOnceAsync(plan, policy, series, scenario, repetition, RunKind.Measured, record, cancellationToken).ConfigureAwait(false));
                }
            }
        }
        finally
        {
            // Not cancellable: a rule left on would disturb everything after the series.
            await SetAsync(allRules, false, CancellationToken.None).ConfigureAwait(false);
            await target.RestoreAsync(CancellationToken.None).ConfigureAwait(false);
        }

        return runs;
    }

    private async Task<SeriesRun> RunOnceAsync(SeriesPlan plan, DeliveryPolicy policy, string series, SeriesScenario scenario,
        int repetition, RunKind kind, Func<SeriesRun, Task> record, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> rules = kind == RunKind.Measured ? scenario.Rules : [];
        log($"[{repetition}/{plan.Repetitions}] {scenario.Label} ({(kind == RunKind.Control ? "control" : "measurement")}) …");
        if (!await target.PrepareAsync(cancellationToken).ConfigureAwait(false))
        {
            log("    Note: the sender was not connected before the run.");
        }

        DateTimeOffset startedAt = time.GetUtcNow();
        KitReport report;
        try
        {
            await SetAsync(rules, true, cancellationToken).ConfigureAwait(false);
            report = await target.SendAsync($"lab-series {series} {scenario.Label} #{repetition} {kind}", policy, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await SetAsync(rules, false, CancellationToken.None).ConfigureAwait(false);
        }

        // Rules are off now: from here on the follow-up measures recovery.
        FollowUp? followUp = await target.FollowAsync(report, TimeSpan.FromSeconds(plan.DrainTimeout), policy.PollInterval, cancellationToken).ConfigureAwait(false);
        var run = new SeriesRun(series, ToolVersion, scenario.Label, repetition, kind, rules, scenario.Proxy, startedAt, report, followUp);
        log($"    {report.Outcome}" + (followUp is { Settled: false } ? ", not delivered after the disturbance was lifted" : "")
            + (followUp is { Copies: > 1 } f ? $", {f.Copies} copies" : ""));
        await record(run).ConfigureAwait(false);
        if (plan.Pause > 0)
        {
            await Task.Delay(TimeSpan.FromSeconds(plan.Pause), time, cancellationToken).ConfigureAwait(false);
        }

        return run;
    }

    private async Task SetAsync(IReadOnlyList<string> rules, bool enabled, CancellationToken cancellationToken)
    {
        foreach (var rule in rules)
        {
            await lab.SetAsync(rule, enabled, cancellationToken).ConfigureAwait(false);
        }
    }

    public static string ToolVersion { get; } =
        typeof(SeriesRunner).Assembly.GetName().Version?.ToString() ?? "unknown";
}
