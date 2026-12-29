using System.Globalization;
using System.Net;

namespace EmergencyKit.Analysis;

public sealed record TcpResult(bool Connected, TimeSpan Elapsed, string? Error)
{
    public string Describe(DnsEndPoint endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        return Connected
            ? string.Create(CultureInfo.InvariantCulture, $"{endpoint.Host}:{endpoint.Port} reachable ({Elapsed.TotalMilliseconds:0} ms)")
            : $"{endpoint.Host}:{endpoint.Port} not reachable ({Error})";
    }
}
