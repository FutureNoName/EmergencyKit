using System.Net;
using EmailPinger.Core.Configuration;
using EmailPinger.Core.Probing;
using EmergencyKit.DeltaChat;

namespace EmergencyKit.Tests.Fakes;

/// <summary>Probe fake. The script gets the endpoint, the SOCKS5 proxy (null = direct) and the call number.</summary>
internal sealed class FakeProbe(Func<MailServerEndpoint, DnsEndPoint?, int, bool> reachable) : IMailEndpointProbe
{
    public FakeProbe(Func<MailServerEndpoint, bool> reachable) : this((e, _, _) => reachable(e)) { }

    public List<(MailServerEndpoint Endpoint, bool Validate, DnsEndPoint? Proxy)> Calls { get; } = [];

    /// <summary>Stage a failed probe stops at; decides the failure class.</summary>
    public ProbeStage FailureStage { get; init; } = ProbeStage.Tcp;

    public Task<ProbeResult> ProbeAsync(MailServerEndpoint endpoint, bool validateCertificates, CancellationToken cancellationToken) =>
        Probe(endpoint, validateCertificates, null);

    public Task<ProbeResult> ProbeViaSocks5Async(MailServerEndpoint endpoint, bool validateCertificates, DnsEndPoint proxy, CancellationToken cancellationToken) =>
        Probe(endpoint, validateCertificates, proxy);

    private Task<ProbeResult> Probe(MailServerEndpoint endpoint, bool validate, DnsEndPoint? proxy)
    {
        Calls.Add((endpoint, validate, proxy));
        return Task.FromResult(reachable(endpoint, proxy, Calls.Count - 1)
            ? new ProbeResult(endpoint, ProbeStatus.Ok, ConnectTime: TimeSpan.FromMilliseconds(5)) { Stage = ProbeStage.Complete }
            : FailureStage == ProbeStage.Tcp
                ? new ProbeResult(endpoint, ProbeStatus.ConnectionRefused, Error: "Connection refused") { Stage = ProbeStage.Tcp }
                : new ProbeResult(endpoint, ProbeStatus.TlsFailed, Error: "reset") { Stage = FailureStage });
    }
}
