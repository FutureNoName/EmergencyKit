using System.Net;
using EmailPinger.Core.Analysis;
using EmailPinger.Core.Configuration;
using EmailPinger.Core.Probing;
using EmergencyKit.Analysis;
using EmergencyKit.Channels;
using EmergencyKit.DeltaChat;
using EmergencyKit.Tests.Fakes;

namespace EmergencyKit.Tests.DeltaChat;

public class DeltaChatChannelTests
{
    private static readonly NetworkSnapshot s_empty = NetworkSnapshot.From(DateTimeOffset.UnixEpoch, []);

    private static object Transport(string security = "ssl", int imapPort = 993, int smtpPort = 465, string certificates = "automatic") => new
    {
        addr = "alice@ru.lab",
        imapServer = "imap.ru.lab",
        imapPort,
        imapSecurity = security,
        smtpServer = "smtp.ru.lab",
        smtpPort,
        smtpSecurity = security,
        certificateChecks = certificates,
    };

    private static ScriptedRpc Rpc(object[] transports, string? proxyEnabled = null, string? proxyUrl = null, int state = 0) => new(new()
    {
        ["list_transports"] = () => transports,
        ["batch_get_config"] = () => new Dictionary<string, string?> { ["proxy_enabled"] = proxyEnabled, ["proxy_url"] = proxyUrl },
        ["get_message"] = () => new { state, error = (string?)null },
    });

    [Fact]
    public async Task BothProtocolsReachableIsLikely()
    {
        var probe = new FakeProbe(_ => true);

        Assessment assessment = await new DeltaChatChannel(Rpc([Transport()]), 1, probe, new FakeTcp(_ => true)).AssessAsync(s_empty, CancellationToken.None);

        Assert.Equal(Viability.Likely, assessment.Viability);
        Assert.Equal([MailProtocol.Smtp, MailProtocol.Smtp, MailProtocol.Imap, MailProtocol.Imap], probe.Calls.Select(c => c.Endpoint.Protocol));
        Assert.All(assessment.Checks, c => Assert.Equal((2, 2, FailureClass.None, "direct"), (c.Samples, c.Successes, c.Failure, c.Route)));
        Assert.All(probe.Calls, c => Assert.True(c.Validate));
    }

    [Fact]
    public async Task OnlySendingReachableIsPossible()
    {
        var probe = new FakeProbe(e => e.Protocol == MailProtocol.Smtp);

        Assessment assessment = await new DeltaChatChannel(Rpc([Transport()]), 1, probe, new FakeTcp(_ => true)).AssessAsync(s_empty, CancellationToken.None);

        Assert.Equal(Viability.Possible, assessment.Viability);
        Assert.Contains(assessment.Evidence, e => e.Contains("read receipts", StringComparison.Ordinal));
    }

    [Fact]
    public async Task NothingReachableIsUnlikely()
    {
        Assessment assessment = await new DeltaChatChannel(Rpc([Transport()]), 1, new FakeProbe(_ => false), new FakeTcp(_ => true))
            .AssessAsync(s_empty, CancellationToken.None);

        Assert.Equal(Viability.Unlikely, assessment.Viability);
    }

    [Fact]
    public async Task SecondRelayRescuesTheProfile()
    {
        var other = new { addr = "alice@fr.lab", imapServer = "imap.fr.lab", smtpServer = "smtp.fr.lab", imapPort = 993, smtpPort = 465 };
        var probe = new FakeProbe(e => e.Host.EndsWith("fr.lab", StringComparison.Ordinal));

        Assessment assessment = await new DeltaChatChannel(Rpc([Transport(), other]), 1, probe, new FakeTcp(_ => true)).AssessAsync(s_empty, CancellationToken.None);

        Assert.Equal(Viability.Likely, assessment.Viability);
        Assert.Equal(8, probe.Calls.Count);
    }

    [Fact]
    public async Task NoRelayIsUnlikely()
    {
        var probe = new FakeProbe(_ => true);

        Assessment assessment = await new DeltaChatChannel(Rpc([]), 1, probe, new FakeTcp(_ => true)).AssessAsync(s_empty, CancellationToken.None);

        Assert.Equal(Viability.Unlikely, assessment.Viability);
        Assert.Empty(probe.Calls);
    }

    [Theory]
    [InlineData("ssl", 993, TlsMode.Implicit)]
    [InlineData("starttls", 993, TlsMode.StartTls)]
    [InlineData("plain", 993, TlsMode.None)]
    [InlineData("automatic", 143, TlsMode.StartTls)]
    [InlineData("automatic", 993, TlsMode.Implicit)]
    public async Task ProbesWithDeltaChatsTlsMode(string security, int imapPort, TlsMode expected)
    {
        var probe = new FakeProbe(_ => true);

        await new DeltaChatChannel(Rpc([Transport(security, imapPort)]), 1, probe, new FakeTcp(_ => true)).AssessAsync(s_empty, CancellationToken.None);

        MailServerEndpoint imap = probe.Calls.First(c => c.Endpoint.Protocol == MailProtocol.Imap).Endpoint;
        Assert.Equal(expected, imap.Tls);
        Assert.Equal(("imap.ru.lab", imapPort), (imap.Host, imap.Port));
    }

    [Fact]
    public async Task AcceptInvalidCertificatesProbesLeniently()
    {
        var probe = new FakeProbe(_ => true);

        await new DeltaChatChannel(Rpc([Transport(certificates: "acceptInvalidCertificates")]), 1, probe, new FakeTcp(_ => true))
            .AssessAsync(s_empty, CancellationToken.None);

        Assert.All(probe.Calls, c => Assert.False(c.Validate));
    }

    [Theory]
    [InlineData(true, Viability.Possible)]
    [InlineData(false, Viability.Unlikely)]
    public async Task NonSocksProxyIsOnlyCheckedForReachability(bool reachable, Viability expected)
    {
        var probe = new FakeProbe(_ => true);
        var tcp = new FakeTcp(_ => reachable);
        ScriptedRpc rpc = Rpc([Transport()], proxyEnabled: "1", proxyUrl: "http://127.0.0.1:8080\nsocks5://other:1080");

        Assessment assessment = await new DeltaChatChannel(rpc, 1, probe, tcp).AssessAsync(s_empty, CancellationToken.None);

        Assert.Equal(expected, assessment.Viability);
        Assert.Equal(8080, Assert.Single(tcp.Calls).Port);
        Assert.Empty(probe.Calls);
    }

    [Fact]
    public async Task SocksProxyProbesTheRelaysThroughIt()
    {
        var probe = new FakeProbe(_ => true);
        ScriptedRpc rpc = Rpc([Transport()], proxyEnabled: "1", proxyUrl: "socks5://127.0.0.1:25300");

        Assessment assessment = await new DeltaChatChannel(rpc, 1, probe, new FakeTcp(_ => true)).AssessAsync(s_empty, CancellationToken.None);

        Assert.Equal(Viability.Likely, assessment.Viability);
        Assert.Equal(4, probe.Calls.Count);
        Assert.All(probe.Calls, c => Assert.Equal(new DnsEndPoint("127.0.0.1", 25300), c.Proxy));
        Assert.Contains(assessment.Checks, c => c.Route == "socks5://127.0.0.1:25300" && c.Target == "SMTP smtp.ru.lab:465");
    }

    [Fact]
    public async Task UnreachableSocksProxyIsUnlikelyWithoutProbing()
    {
        var probe = new FakeProbe(_ => true);
        ScriptedRpc rpc = Rpc([Transport()], proxyEnabled: "1", proxyUrl: "socks5://127.0.0.1:25399");

        Assessment assessment = await new DeltaChatChannel(rpc, 1, probe, new FakeTcp(_ => false)).AssessAsync(s_empty, CancellationToken.None);

        Assert.Equal(Viability.Unlikely, assessment.Viability);
        Assert.Empty(probe.Calls);
        Assert.Equal(FailureClass.TcpIp, Assert.Single(assessment.Checks).Failure);
    }

    [Fact]
    public async Task MixedSamplesMakeAReachableRelayOnlyPossible()
    {
        // Second SMTP sample fails: the path works, but not reliably.
        var probe = new FakeProbe((e, _, call) => !(e.Protocol == MailProtocol.Smtp && call == 1));

        Assessment assessment = await new DeltaChatChannel(Rpc([Transport()]), 1, probe, new FakeTcp(_ => true)).AssessAsync(s_empty, CancellationToken.None);

        Assert.Equal(Viability.Possible, assessment.Viability);
        EndpointCheck smtp = assessment.Checks.Single(c => c.Target.StartsWith("SMTP", StringComparison.Ordinal));
        Assert.True(smtp.Unstable);
        Assert.Equal("tcp_ip", smtp.Ooni);
        Assert.Contains(assessment.Evidence, e => e.Contains("unstable", StringComparison.Ordinal));
    }

    [Fact]
    public async Task FailureClassFollowsTheFailedStage()
    {
        var probe = new FakeProbe(_ => false) { FailureStage = ProbeStage.TlsOrGreeting };

        Assessment assessment = await new DeltaChatChannel(Rpc([Transport()]), 1, probe, new FakeTcp(_ => true), probeSamples: 3)
            .AssessAsync(s_empty, CancellationToken.None);

        Assert.Equal(Viability.Unlikely, assessment.Viability);
        Assert.All(assessment.Checks, c => Assert.Equal((3, 0, FailureClass.Tls, "http-failure"), (c.Samples, c.Successes, c.Failure, c.Ooni)));
    }

    [Fact]
    public async Task DisabledProxyIsIgnored()
    {
        var tcp = new FakeTcp(_ => true);
        ScriptedRpc rpc = Rpc([Transport()], proxyEnabled: "0", proxyUrl: "socks5://127.0.0.1:25300");

        await new DeltaChatChannel(rpc, 1, new FakeProbe(_ => true), tcp).AssessAsync(s_empty, CancellationToken.None);

        Assert.Empty(tcp.Calls);
    }

    [Theory]
    [InlineData(MessageStates.OutPending, ChannelDeliveryStatus.Pending)]
    [InlineData(MessageStates.OutFailed, ChannelDeliveryStatus.Failed)]
    [InlineData(MessageStates.OutDelivered, ChannelDeliveryStatus.Accepted)]
    [InlineData(MessageStates.OutMdnReceived, ChannelDeliveryStatus.Confirmed)]
    public async Task MapsMessageStates(int state, ChannelDeliveryStatus expected)
    {
        var channel = new DeltaChatChannel(Rpc([], state: state), 1, new FakeProbe(_ => true), new FakeTcp(_ => true));

        ChannelDeliveryState result = await channel.GetStateAsync(new SendAttempt("deltachat", "42"), CancellationToken.None);

        Assert.Equal(expected, result.Status);
    }

    [Fact]
    public async Task StateCarriesEventTimes()
    {
        var events = new FixedEvents { [(1, 42, MessageEventKind.Delivered)] = 10, [(1, 42, MessageEventKind.Read)] = 20 };
        var channel = new DeltaChatChannel(Rpc([], state: MessageStates.OutMdnReceived), 1, new FakeProbe(_ => true), new FakeTcp(_ => true), events: events);

        ChannelDeliveryState result = await channel.GetStateAsync(new SendAttempt("deltachat", "42"), CancellationToken.None);

        Assert.Equal((10L, 20L), (result.AcceptedAt, result.ConfirmedAt));
    }

    [Fact]
    public void ZeroSamplesAreRejected() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new DeltaChatChannel(Rpc([]), 1, new FakeProbe(_ => true), new FakeTcp(_ => true), probeSamples: 0));
}
