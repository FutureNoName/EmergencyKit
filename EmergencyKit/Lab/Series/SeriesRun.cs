using EmergencyKit.Delivery;

namespace EmergencyKit.Lab.Series;

/// <summary>One line of the series' JSONL file.</summary>
public sealed record SeriesRun(
    string Series,
    string ToolVersion,
    string Scenario,
    int Repetition,
    RunKind Kind,
    IReadOnlyList<string> Rules,
    string? Proxy,
    DateTimeOffset StartedAt,
    KitReport Report,
    FollowUp? FollowUp);
