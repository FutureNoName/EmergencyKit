using System.Net;
using EmailPinger.Core.Configuration;
using EmailPinger.Core.Probing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EmergencyKit.DeltaChat;

/// <summary>
/// EmailPinger's probe: DNS, TCP, TLS and mail greeting, no login. No retries inside one sample: the channel
/// takes several samples itself, so a flaky path shows up as such instead of being hidden by a retry.
/// </summary>
public sealed class PingerMailEndpointProbe(TimeSpan timeout) : IMailEndpointProbe
{
    private readonly MailKitServerProbe _strict = Create(timeout, validate: true);
    private readonly MailKitServerProbe _lenient = Create(timeout, validate: false);

    public Task<ProbeResult> ProbeAsync(MailServerEndpoint endpoint, bool validateCertificates, CancellationToken cancellationToken) =>
        Select(validateCertificates).ProbeAsync(endpoint, cancellationToken);

    public Task<ProbeResult> ProbeViaSocks5Async(MailServerEndpoint endpoint, bool validateCertificates, DnsEndPoint proxy, CancellationToken cancellationToken) =>
        Select(validateCertificates).ProbeViaSocks5Async(endpoint, proxy, cancellationToken);

    private MailKitServerProbe Select(bool validateCertificates) => validateCertificates ? _strict : _lenient;

    private static MailKitServerProbe Create(TimeSpan timeout, bool validate) => new(
        new MailKitClientFactory(),
        Options.Create(new PingerSettings { Retries = 0, TimeoutSeconds = timeout.TotalSeconds, ValidateCertificates = validate }),
        NullLogger<MailKitServerProbe>.Instance);
}
