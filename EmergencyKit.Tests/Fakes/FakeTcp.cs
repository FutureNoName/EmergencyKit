using System.Net;
using EmergencyKit.Analysis;

namespace EmergencyKit.Tests.Fakes;

internal sealed class FakeTcp(Func<DnsEndPoint, bool> reachable) : ITcpReachability
{
    public List<DnsEndPoint> Calls { get; } = [];

    public Task<TcpResult> ConnectAsync(DnsEndPoint endpoint, CancellationToken cancellationToken)
    {
        Calls.Add(endpoint);
        return Task.FromResult(reachable(endpoint)
            ? new TcpResult(true, TimeSpan.FromMilliseconds(3), null)
            : new TcpResult(false, TimeSpan.FromMilliseconds(3), "refused"));
    }
}
