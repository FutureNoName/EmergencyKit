using System.Text.Json.Serialization;

namespace EmergencyKit.DeltaChat;

/// <summary>The fields of a Delta Chat contact (<c>get_contacts</c>) the kit uses to find a recipient.</summary>
public sealed record Contact
{
    [JsonPropertyName("id")]
    public int Id { get; init; }

    [JsonPropertyName("address")]
    public string? Address { get; init; }

    [JsonPropertyName("displayName")]
    public string? DisplayName { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }
}
