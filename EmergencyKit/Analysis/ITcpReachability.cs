using System.Net;

namespace EmergencyKit.Analysis;

/// <summary>Plain TCP connect with a deadline. Used for reference endpoints, proxies and catalog endpoints.</summary>
public interface ITcpReachability
{
    Task<TcpResult> ConnectAsync(DnsEndPoint endpoint, CancellationToken cancellationToken);
}
