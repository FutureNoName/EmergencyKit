using System.Globalization;
using EmergencyKit.Analysis;
using EmergencyKit.Channels;
using EmergencyKit.Delivery;

namespace EmergencyKit.Cli;

/// <summary>Console text for <c>check</c> and <c>send</c>. No I/O, so the wording is unit-testable.</summary>
public static class KitReportFormatter
{
    public static string FormatAssessment(NetworkSnapshot snapshot, IReadOnlyList<Assessment> assessments)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(assessments);
        var lines = new List<string> { "Network" };
        lines.AddRange(snapshot.Facts.Values.OrderBy(f => f.Name, StringComparer.Ordinal)
            .Select(f => $"  {f.Name}: {Describe(f.State)} – {f.Evidence}"));
        lines.Add("");
        lines.Add("Channel ratings");
        foreach (Assessment assessment in assessments)
        {
            lines.Add($"  {assessment.DisplayName}: {Describe(assessment.Viability)}");
            lines.AddRange(assessment.Evidence.Select(e => $"    - {e}"));
        }

        return string.Join(Environment.NewLine, lines);
    }

    public static string FormatReport(KitReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var lines = new List<string> { FormatAssessment(report.Snapshot, report.Assessments), "", $"Message {report.MessageId:D}" };
        if (report.Attempts.Count == 0)
        {
            lines.Add("  No channel that can send was suitable.");
        }

        foreach (AttemptRecord attempt in report.Attempts)
        {
            lines.Add($"  {Name(report, attempt.ChannelId)}: {Describe(attempt)}");
            if (attempt.MayStillBeSent)
            {
                lines.Add("    The message stays in this channel's queue and may still arrive later.");
            }
        }

        lines.Add("");
        lines.Add(report.Outcome switch
        {
            KitOutcome.Confirmed => "Result: delivered and confirmed by the recipient.",
            KitOutcome.AcceptedUnconfirmed => "Result: partial success. A server accepted the message, but the recipient has not confirmed it (yet). " +
                "If there are problems between the servers, it may arrive much later.",
            _ => "Result: not delivered.",
        });

        if (report.Outcome == KitOutcome.Confirmed)
        {
            return string.Join(Environment.NewLine, lines);
        }

        lines.Add("");
        lines.Add(report.Outcome == KitOutcome.AcceptedUnconfirmed
            ? "If no confirmation arrives, these could work in theory:"
            : "Other options that could work in theory:");
        if (report.Suggestions.Count == 0)
        {
            lines.Add("  None. No known option is promising under the measured conditions.");
        }

        foreach (Suggestion suggestion in report.Suggestions)
        {
            lines.Add($"  {suggestion.Assessment.DisplayName} ({Describe(suggestion.Assessment.Viability)})");
            if (suggestion.Guidance is { } guidance)
            {
                lines.Add($"    {guidance.Summary}");
                if (guidance.Prerequisites.Count > 0)
                {
                    lines.Add($"    Prerequisites: {string.Join("; ", guidance.Prerequisites)}");
                }

                if (guidance.MoreInformation is { } link)
                {
                    lines.Add($"    More: {link}");
                }
            }

            lines.AddRange(suggestion.Assessment.Evidence.Select(e => $"    - {e}"));
        }

        lines.Add("If the message is also sent with another tool, it may arrive twice.");
        return string.Join(Environment.NewLine, lines);
    }

    private static string Name(KitReport report, string channelId) =>
        report.Assessments.FirstOrDefault(a => a.ChannelId == channelId)?.DisplayName ?? channelId;

    private static string Describe(AttemptRecord attempt) => attempt.Result switch
    {
        AttemptResult.Confirmed => string.Create(CultureInfo.InvariantCulture,
            $"confirmed (accepted after {attempt.AcceptedAfter!.Value.TotalSeconds:0.00} s{Arrival(attempt)}, confirmed after {attempt.ConfirmedAfter!.Value.TotalSeconds:0.00} s)"),
        AttemptResult.AcceptedUnconfirmed => string.Create(CultureInfo.InvariantCulture,
            $"accepted after {attempt.AcceptedAfter!.Value.TotalSeconds:0.00} s{Arrival(attempt)}, no confirmation"),
        AttemptResult.Failed => $"failed: {attempt.Error}",
        AttemptResult.AcceptTimeout => "deadline passed, not accepted",
        _ => $"cannot send: {attempt.Error}",
    };

    /// <summary>Arrival is only known where the channel sees the recipient (lab).</summary>
    private static string Arrival(AttemptRecord attempt) => attempt.ArrivedAfter is { } arrived
        ? string.Create(CultureInfo.InvariantCulture, $", arrived after {arrived.TotalSeconds:0.00} s")
        : "";

    private static string Describe(FactState state) => state switch
    {
        FactState.Yes => "yes",
        FactState.No => "no",
        _ => "unknown",
    };

    private static string Describe(Viability viability) => viability switch
    {
        Viability.Likely => "likely",
        Viability.Possible => "possible",
        _ => "unlikely",
    };
}
