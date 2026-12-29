namespace EmergencyKit.Analysis;

/// <summary>One measured statement about the local network, e.g. "internet: Yes".</summary>
public sealed record Fact(string Name, FactState State, string Evidence);
