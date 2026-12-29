using System.Net;
using System.Net.Sockets;

namespace EmergencyKit.Analysis;

/// <summary>
/// Measures <see cref="Facts.Internet"/> (TCP to IP-literal reference endpoints, so DNS problems do not hide
/// a working connection) and <see cref="Facts.Dns"/> (system resolver).
/// </summary>
public sealed class InternetCheck(ITcpReachability tcp, IReadOnlyList<DnsEndPoint> references, string referenceName, TimeSpan dnsTimeout) : INetworkCheck
{
    public async Task<IReadOnlyList<Fact>> RunAsync(CancellationToken cancellationToken)
    {
        var results = new List<string>();
        var any = false;
        foreach (DnsEndPoint reference in references)
        {
            TcpResult result = await tcp.ConnectAsync(reference, cancellationToken).ConfigureAwait(false);
            any |= result.Connected;
            results.Add(result.Describe(reference));
        }

        Fact internet = references.Count == 0
            ? new Fact(Facts.Internet, FactState.Unknown, "No reference endpoints configured.")
            : new Fact(Facts.Internet, any ? FactState.Yes : FactState.No, string.Join("; ", results));
        return [internet, await ResolveAsync(cancellationToken).ConfigureAwait(false)];
    }

    private async Task<Fact> ResolveAsync(CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(dnsTimeout);
        try
        {
            IPAddress[] addresses = await Dns.GetHostAddressesAsync(referenceName, deadline.Token).ConfigureAwait(false);
            return addresses.Length > 0
                ? new Fact(Facts.Dns, FactState.Yes, $"{referenceName} → {string.Join(", ", addresses.Take(3))}")
                : new Fact(Facts.Dns, FactState.No, $"{referenceName}: no address");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new Fact(Facts.Dns, FactState.No, $"{referenceName}: timeout");
        }
        catch (SocketException ex)
        {
            return new Fact(Facts.Dns, FactState.No, $"{referenceName}: {ex.SocketErrorCode}");
        }
    }
}
