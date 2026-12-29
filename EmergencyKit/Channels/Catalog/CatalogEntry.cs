namespace EmergencyKit.Channels.Catalog;

/// <summary>A tool that is described in <c>channels.json</c> but not implemented.</summary>
/// <param name="Id">Unique lower-case ID.</param>
/// <param name="DisplayName">Name shown to the user.</param>
/// <param name="Summary">What the user has to do.</param>
/// <param name="Paths">Alternative ways the tool can work; each lists the facts it needs. One working path is enough.</param>
/// <param name="Prerequisites">Things the kit cannot measure, shown to the user (e.g. "contact added in advance").</param>
/// <param name="Endpoints">Optional host:port list; reachable if any accepts TCP. Feeds the <c>endpoint</c> fact.</param>
/// <param name="MoreInformation">Link shown to the user.</param>
public sealed record CatalogEntry(
    string Id,
    string DisplayName,
    string Summary,
    IReadOnlyList<CatalogPath> Paths,
    IReadOnlyList<string>? Prerequisites = null,
    IReadOnlyList<string>? Endpoints = null,
    Uri? MoreInformation = null);
