using System.Net;
using EmailPinger.Core.Configuration;
using EmailPinger.Core.Probing;

namespace EmergencyKit.DeltaChat;

/// <summary>Seam between the Delta Chat channel and EmailPinger, so the assessment is testable without sockets.</summary>
public interface IMailEndpointProbe
{
    Task<ProbeResult> ProbeAsync(MailServerEndpoint endpoint, bool validateCertificates, CancellationToken cancellationToken);

    /// <summary>Same check through a SOCKS5 proxy; the proxy resolves the host name, so there is no DNS stage.</summary>
    Task<ProbeResult> ProbeViaSocks5Async(MailServerEndpoint endpoint, bool validateCertificates, DnsEndPoint proxy, CancellationToken cancellationToken);
}
