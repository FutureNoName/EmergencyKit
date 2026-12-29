using System.Text.Json;
using System.Text.Json.Serialization;
using EmergencyKit.Analysis;

namespace EmergencyKit.Channels.Catalog;

/// <summary>
/// Channels that are only described, not implemented (channels.json). The kit rates them against the
/// network situation and prints them as options. Adding an entry needs no code change.
/// </summary>
public sealed record ChannelCatalog(IReadOnlyList<CatalogEntry> Channels)
{
    private static readonly JsonSerializerOptions s_jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static ChannelCatalog Parse(string json)
    {
        ChannelCatalog catalog = JsonSerializer.Deserialize<ChannelCatalog>(json, s_jsonOptions)
            ?? throw new InvalidDataException("The channel catalog is empty.");
        IReadOnlyList<string> errors = catalog.Validate();
        return errors.Count == 0 ? catalog
            : throw new InvalidDataException("Invalid channel catalog: " + string.Join(" ", errors));
    }

    public static async Task<ChannelCatalog> LoadAsync(string path, CancellationToken cancellationToken) =>
        Parse(await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false));

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (Channels is null)
        {
            return ["\"channels\" is missing."];
        }

        foreach (IGrouping<string, CatalogEntry> duplicate in Channels.GroupBy(c => c.Id, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            errors.Add($"ID \"{duplicate.Key}\" occurs more than once.");
        }

        foreach (CatalogEntry entry in Channels)
        {
            if (string.IsNullOrWhiteSpace(entry.Id) || entry.Id != entry.Id.ToLowerInvariant())
            {
                errors.Add($"ID \"{entry.Id}\" must be set and lower-case.");
            }

            if (entry.Paths is null || entry.Paths.Count == 0)
            {
                errors.Add($"{entry.Id}: at least one path (\"paths\") is required.");
            }

            foreach (var fact in entry.Paths?.SelectMany(p => p.Requires ?? []) ?? [])
            {
                if (!Facts.Known.Contains(fact))
                {
                    errors.Add($"{entry.Id}: unknown requirement \"{fact}\". Allowed: {string.Join(", ", Facts.Known)}.");
                }
            }

            if (entry.Paths?.Any(p => p.Requires?.Contains(Facts.Endpoint) == true) == true && (entry.Endpoints?.Count ?? 0) == 0)
            {
                errors.Add($"{entry.Id}: \"{Facts.Endpoint}\" needs at least one entry in \"endpoints\".");
            }

            foreach (var endpoint in entry.Endpoints ?? [])
            {
                try
                {
                    TcpReachability.Parse(endpoint);
                }
                catch (FormatException ex)
                {
                    errors.Add($"{entry.Id}: {ex.Message}");
                }
            }
        }

        return errors;
    }
}
