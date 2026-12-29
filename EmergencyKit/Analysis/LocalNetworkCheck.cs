using System.Net;
using System.Net.NetworkInformation;

namespace EmergencyKit.Analysis;

/// <summary>Measures <see cref="Facts.LocalNetwork"/> from the operating system's interface list.</summary>
public sealed class LocalNetworkCheck : INetworkCheck
{
    public Task<IReadOnlyList<Fact>> RunAsync(CancellationToken cancellationToken)
    {
        var interfaces = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .Where(n => n.GetIPProperties().UnicastAddresses.Any(a => !IPAddress.IsLoopback(a.Address)))
            .Select(n => n.Name)
            .ToList();
        IReadOnlyList<Fact> facts =
        [
            new Fact(Facts.LocalNetwork, interfaces.Count > 0 ? FactState.Yes : FactState.No,
                interfaces.Count > 0 ? $"Active interfaces: {string.Join(", ", interfaces)}" : "No active network interface except loopback."),
        ];
        return Task.FromResult(facts);
    }
}
