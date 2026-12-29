namespace EmergencyKit.Analysis;

/// <summary>Result of the analysis that runs before any channel is tried. Missing facts count as unknown.</summary>
public sealed record NetworkSnapshot(DateTimeOffset MeasuredAt, IReadOnlyDictionary<string, Fact> Facts)
{
    public FactState this[string name] => Facts.TryGetValue(name, out Fact? fact) ? fact.State : FactState.Unknown;

    public static NetworkSnapshot From(DateTimeOffset measuredAt, IEnumerable<Fact> facts) =>
        new(measuredAt, facts.GroupBy(f => f.Name, StringComparer.Ordinal).ToDictionary(g => g.Key, Merge, StringComparer.Ordinal));

    /// <summary>Several checks may report the same fact: any Yes wins, otherwise any No, otherwise unknown.</summary>
    private static Fact Merge(IEnumerable<Fact> facts)
    {
        var list = facts.ToList();
        FactState state = list.Any(f => f.State == FactState.Yes) ? FactState.Yes
            : list.Any(f => f.State == FactState.No) ? FactState.No : FactState.Unknown;
        return new Fact(list[0].Name, state, string.Join("; ", list.Select(f => f.Evidence)));
    }
}
