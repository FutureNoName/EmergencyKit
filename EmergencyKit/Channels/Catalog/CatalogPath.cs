namespace EmergencyKit.Channels.Catalog;

public sealed record CatalogPath(string Name, IReadOnlyList<string> Requires);
