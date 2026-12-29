using System.Globalization;
using System.Text;
using EmailPinger.Core.Analysis;
using EmergencyKit.Channels;
using EmergencyKit.Delivery;

namespace EmergencyKit.Lab.Series;

/// <summary>
/// Markdown summary of a series: delivery times per scenario, prediction vs. result, and an OONI-style comparison
/// of each measured run's server checks with its control run. Pure function of the runs, so it is unit-tested
/// and can be regenerated from the JSONL file.
/// </summary>
public static class SeriesSummary
{
    private const string Channel = "deltachat";
    private static readonly CultureInfo s_invariant = CultureInfo.InvariantCulture;

    /// <summary>Outcome of the Delta Chat attempt in one run (the pipeline may skip it).</summary>
    public static string DeltaChatOutcome(KitReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return report.Attempts.FirstOrDefault(a => a.ChannelId == Channel)?.Result switch
        {
            AttemptResult.Confirmed => "confirmed",
            AttemptResult.AcceptedUnconfirmed => "accepted only",
            null => "not tried",
            _ => "not delivered",
        };
    }

    /// <summary>
    /// OONI's comparison for one server: failure only in the measurement is a blocking sign of the failing step;
    /// failure in both is no sign of blocking (server or path broken anyway); an unstable or missing control is undecidable.
    /// </summary>
    public static BlockingVerdict Compare(EndpointCheck measured, EndpointCheck? control)
    {
        ArgumentNullException.ThrowIfNull(measured);
        if (measured.Successes == measured.Samples)
        {
            return new(FailureClass.None, true);
        }

        if (control is null || control.Unstable)
        {
            return new(null, null);
        }

        if (control.Successes == 0)
        {
            return new(FailureClass.None, false);
        }

        return new(measured.Failure, false);
    }

    public static string Format(IReadOnlyList<SeriesRun> runs)
    {
        ArgumentNullException.ThrowIfNull(runs);
        var md = new StringBuilder();
        SeriesRun? first = runs.Count > 0 ? runs[0] : null;
        md.AppendLine(s_invariant, $"# Measurement series {first?.Series ?? "-"}");
        md.AppendLine();
        if (first is null)
        {
            return md.AppendLine("No runs.").ToString();
        }

        md.AppendLine(s_invariant, $"EmergencyKit {first.ToolVersion}, {runs.Count} runs, start {runs.Min(r => r.StartedAt):u}, end {runs.Max(r => r.StartedAt):u}.");
        md.AppendLine("Times in seconds as median [min–max] over the runs in which the step happened; n = number of those runs.");
        md.AppendLine();

        Delivery(md, runs);
        Prediction(md, runs);
        Ooni(md, runs);
        Validity(md, runs);
        return md.ToString();
    }

    private static void Delivery(StringBuilder md, IReadOnlyList<SeriesRun> runs)
    {
        md.AppendLine("## Delivery");
        md.AppendLine();
        md.AppendLine("| Scenario | Run | n | confirmed | accepted only | not delivered | Acceptance | Arrival | Confirmation | arrived later | Recovery time arrival | confirmed later | Recovery time confirmation | Duplicates |");
        md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (IGrouping<(string Scenario, RunKind Kind), SeriesRun> group in runs.GroupBy(r => (r.Scenario, r.Kind)).OrderBy(g => Order(runs, g.Key.Scenario)).ThenBy(g => g.Key.Kind))
        {
            var attempts = group.Select(r => r.Report.Attempts.FirstOrDefault(a => a.ChannelId == Channel)).ToList();
            var outcomes = group.Select(r => DeltaChatOutcome(r.Report)).ToList();
            var late = group.Where(r => r.FollowUp?.ArrivedAfterRecovery is not null).ToList();
            var lateConfirmed = group.Where(r => r.FollowUp?.ConfirmedAfterRecovery is not null).ToList();
            md.AppendLine(s_invariant,
                $"| {group.Key.Scenario} | {(group.Key.Kind == RunKind.Control ? "control" : "measurement")} | {group.Count()} | " +
                $"{outcomes.Count(o => o == "confirmed")} | {outcomes.Count(o => o == "accepted only")} | {outcomes.Count(o => o is "not delivered" or "not tried")} | " +
                $"{Stats(attempts.Select(a => a?.AcceptedAfter))} | {Stats(attempts.Select(a => a?.ArrivedAfter))} | {Stats(attempts.Select(a => a?.ConfirmedAfter))} | " +
                $"{late.Count} | {Stats(late.Select(r => r.FollowUp!.ArrivedAfterRecovery))} | " +
                $"{lateConfirmed.Count} | {Stats(lateConfirmed.Select(r => r.FollowUp!.ConfirmedAfterRecovery))} | {group.Count(r => r.FollowUp is { Copies: > 1 })} |");
        }

        md.AppendLine();
        md.AppendLine("\"… later\": the step only happened after the disturbance was lifted; the recovery time counts from that moment.");
        md.AppendLine();
    }

    private static void Prediction(StringBuilder md, IReadOnlyList<SeriesRun> runs)
    {
        string[] columns = ["confirmed", "accepted only", "not delivered", "not tried"];
        md.AppendLine("## Prediction and result (Delta Chat, all runs)");
        md.AppendLine();
        md.AppendLine(s_invariant, $"| Rating | {string.Join(" | ", columns)} |");
        md.AppendLine(s_invariant, $"|---|{string.Concat(columns.Select(_ => "---|"))}");
        foreach (Viability viability in new[] { Viability.Likely, Viability.Possible, Viability.Unlikely })
        {
            var row = runs.Where(r => r.Report.Assessments.FirstOrDefault(a => a.ChannelId == Channel)?.Viability == viability)
                .Select(r => DeltaChatOutcome(r.Report)).ToList();
            md.AppendLine(s_invariant, $"| {viability} | {string.Join(" | ", columns.Select(c => row.Count(o => o == c)))} |");
        }

        md.AppendLine();
    }

    private static void Ooni(StringBuilder md, IReadOnlyList<SeriesRun> runs)
    {
        md.AppendLine("## Comparison with the control (OONI scheme)");
        md.AppendLine();
        md.AppendLine("blocking: failure class that only occurred in the measurement (dns, tcp_ip, http-failure = TLS/mail protocol); "
            + "false = no sign; unclear = control was missing or unstable. accessible = all samples of the measurement succeeded.");
        md.AppendLine();
        md.AppendLine("| Scenario | Server | Route | blocking | accessible | unstable measurements |");
        md.AppendLine("|---|---|---|---|---|---|");
        var measured = runs.Where(r => r.Kind == RunKind.Measured).ToList();
        var rows = new Dictionary<(string Scenario, string Target, string Route), List<(BlockingVerdict Verdict, bool Unstable)>>();
        foreach (SeriesRun run in measured)
        {
            SeriesRun? control = runs.FirstOrDefault(r => r.Kind == RunKind.Control && r.Scenario == run.Scenario && r.Repetition == run.Repetition);
            foreach (EndpointCheck check in Checks(run))
            {
                EndpointCheck? match = control is null ? null : Checks(control).FirstOrDefault(c => c.Target == check.Target && c.Route == check.Route);
                (string Scenario, string Target, string Route) key = (run.Scenario, check.Target, check.Route);
                if (!rows.TryGetValue(key, out List<(BlockingVerdict Verdict, bool Unstable)>? list))
                {
                    rows[key] = list = [];
                }

                list.Add((Compare(check, match), check.Unstable));
            }
        }

        foreach (var ((scenario, target, route), list) in rows.OrderBy(r => Order(runs, r.Key.Scenario)))
        {
            var blocking = string.Join(", ", list.GroupBy(v => v.Verdict.Blocking?.ToOoni() ?? "unclear")
                .OrderByDescending(g => g.Count()).Select(g => string.Create(s_invariant, $"{g.Key} ×{g.Count()}")));
            md.AppendLine(s_invariant,
                $"| {scenario} | {target} | {route} | {blocking} | {list.Count(v => v.Verdict.Accessible == true)}/{list.Count} | {list.Count(v => v.Unstable)} |");
        }

        md.AppendLine();
    }

    private static void Validity(StringBuilder md, IReadOnlyList<SeriesRun> runs)
    {
        var failed = runs.Where(r => r.Kind == RunKind.Control && DeltaChatOutcome(r.Report) != "confirmed").ToList();
        md.AppendLine("## Validity");
        md.AppendLine();
        md.AppendLine(failed.Count == 0
            ? "All control runs were delivered and confirmed: deviations in the measured runs are caused by the rules."
            : string.Create(s_invariant, $"{failed.Count} control runs were not confirmed ({string.Join(", ", failed.Select(r => $"{r.Scenario} #{r.Repetition}"))}). ")
              + "For these repetitions the measurement cannot be clearly attributed to the disturbance.");
    }

    private static IEnumerable<EndpointCheck> Checks(SeriesRun run) =>
        run.Report.Assessments.FirstOrDefault(a => a.ChannelId == Channel)?.Checks ?? [];

    private static int Order(IReadOnlyList<SeriesRun> runs, string scenario) =>
        runs.Select(r => r.Scenario).Distinct(StringComparer.Ordinal).ToList().IndexOf(scenario);

    private static string Stats(IEnumerable<TimeSpan?> values)
    {
        var seconds = values.Where(v => v is not null).Select(v => v!.Value.TotalSeconds).Order().ToArray();
        if (seconds.Length == 0)
        {
            return "–";
        }

        var mid = seconds.Length / 2;
        var median = seconds.Length % 2 == 1 ? seconds[mid] : (seconds[mid - 1] + seconds[mid]) / 2;
        return string.Create(s_invariant, $"{median:0.00} [{seconds[0]:0.00}–{seconds[^1]:0.00}] (n={seconds.Length})");
    }
}
