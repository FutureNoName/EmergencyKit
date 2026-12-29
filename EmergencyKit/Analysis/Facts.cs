namespace EmergencyKit.Analysis;

/// <summary>Names of the facts the kit knows. Catalog entries may only require these.</summary>
public static class Facts
{
    /// <summary>At least one reference endpoint on the internet accepted a TCP connection.</summary>
    public const string Internet = "internet";

    /// <summary>The system resolver answered for the reference name.</summary>
    public const string Dns = "dns";

    /// <summary>A non-loopback network interface is up with an address (no statement about internet).</summary>
    public const string LocalNetwork = "local-network";

    /// <summary>Not measured by the kit; always unknown unless a check is added.</summary>
    public const string Bluetooth = "bluetooth";

    /// <summary>Not measured by the kit; always unknown unless a check is added.</summary>
    public const string Tor = "tor";

    /// <summary>LoRa radio hardware attached. Not measured; always unknown unless a check is added.</summary>
    public const string LoraRadio = "lora-radio";

    /// <summary>Per catalog entry: at least one of the entry's own endpoints accepted a TCP connection.</summary>
    public const string Endpoint = "endpoint";

    public static IReadOnlySet<string> Known { get; } =
        new HashSet<string>(StringComparer.Ordinal) { Internet, Dns, LocalNetwork, Bluetooth, Tor, LoraRadio, Endpoint };
}
