using EmergencyKit.Analysis;
using EmergencyKit.Channels;

namespace EmergencyKit.Delivery;

public sealed record KitReport(
    Guid MessageId,
    NetworkSnapshot Snapshot,
    IReadOnlyList<Assessment> Assessments,
    IReadOnlyList<AttemptRecord> Attempts,
    KitOutcome Outcome,
    IReadOnlyList<Suggestion> Suggestions)
{
    public int ExitCode => Outcome switch
    {
        KitOutcome.Confirmed => 0,
        KitOutcome.AcceptedUnconfirmed => 1,
        _ => 2,
    };
}
