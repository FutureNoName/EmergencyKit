namespace EmergencyKit.Lab.Series;

/// <summary>One disturbance to measure: the MailNetworkLab rules switched on during the run, optionally a sender proxy.</summary>
/// <param name="Label">Name of the scenario in the results.</param>
/// <param name="Rules">IDs of the rules that are on during the measured run.</param>
/// <param name="Proxy">Sender's Delta Chat proxy during the scenario (control and measured run); null = no proxy.</param>
public sealed record SeriesScenario(string Label, IReadOnlyList<string> Rules, string? Proxy = null);
