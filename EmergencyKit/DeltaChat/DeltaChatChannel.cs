using System.Globalization;
using System.Net;
using System.Text.Json;
using EmailPinger.Core.Analysis;
using EmailPinger.Core.Configuration;
using EmailPinger.Core.Probing;
using EmergencyKit.Analysis;
using EmergencyKit.Channels;

namespace EmergencyKit.DeltaChat;

/// <summary>
/// Delta Chat as a messaging channel. The assessment probes exactly the relays of the profile
/// (list_transports) with EmailPinger, the way Delta Chat would connect: same host, port, TLS mode and
/// certificate policy, and through the same SOCKS5 proxy if one is active. Each server is probed several times
/// (<paramref name="probeSamples"/>), so an unstable path is told apart from a blocked one. Other proxy kinds
/// (HTTP CONNECT, Shadowsocks) can only be checked for reachability of the proxy itself.
/// </summary>
/// <param name="rpc">Connection to the Delta Chat server.</param>
/// <param name="accountId">Delta Chat account used for sending.</param>
/// <param name="probe">Checks the relays.</param>
/// <param name="tcp">Checks the proxy.</param>
/// <param name="probeSamples">Samples per server.</param>
/// <param name="events">Optional event log; gives exact times for "accepted" and "confirmed".</param>
public sealed class DeltaChatChannel(
    IDeltaChatRpc rpc, int accountId, IMailEndpointProbe probe, ITcpReachability tcp, int probeSamples = 2, IMessageEvents? events = null)
    : IMessagingChannel
{
    private readonly int _samples = probeSamples >= 1 ? probeSamples : throw new ArgumentOutOfRangeException(nameof(probeSamples));

    public string Id => "deltachat";

    public string DisplayName => "Delta Chat";

    public async Task<Assessment> AssessAsync(NetworkSnapshot snapshot, CancellationToken cancellationToken)
    {
        IReadOnlyList<Transport> transports = await ListTransportsAsync(cancellationToken).ConfigureAwait(false);
        if (transports.Count == 0)
        {
            return Rate(Viability.Unlikely, [$"Account {accountId} has no relay configured."], []);
        }

        var evidence = new List<string>();
        var checks = new List<EndpointCheck>();
        DnsEndPoint? socks = null;
        if (await ReadActiveProxyAsync(cancellationToken).ConfigureAwait(false) is { } proxy)
        {
            var endpoint = new DnsEndPoint(proxy.Host, proxy.Port > 0 ? proxy.Port : proxy.Scheme switch { "socks5" => 1080, "http" => 80, _ => 443 });
            TcpResult reach = await tcp.ConnectAsync(endpoint, cancellationToken).ConfigureAwait(false);
            var route = $"{proxy.Scheme}://{endpoint.Host}:{endpoint.Port}";
            evidence.Add($"Proxy {route}: {reach.Describe(endpoint)}");
            checks.Add(new EndpointCheck($"proxy {endpoint.Host}:{endpoint.Port}", "direct", 1, reach.Connected ? 1 : 0,
                reach.Connected ? FailureClass.None : FailureClass.TcpIp, reach.Connected ? reach.Elapsed.TotalMilliseconds : null));
            if (!reach.Connected)
            {
                return Rate(Viability.Unlikely, evidence, checks);
            }

            if (proxy.Scheme != "socks5")
            {
                evidence.Add("The relays behind this kind of proxy cannot be checked in advance; the attempt will show.");
                return Rate(Viability.Possible, evidence, checks);
            }

            socks = endpoint;
        }

        var sendOnly = false;
        var complete = false;
        var unstable = false;
        foreach (Transport transport in transports)
        {
            EndpointCheck smtp = await CheckAsync(transport, transport.Smtp, socks, evidence, cancellationToken).ConfigureAwait(false);
            EndpointCheck imap = await CheckAsync(transport, transport.Imap, socks, evidence, cancellationToken).ConfigureAwait(false);
            checks.Add(smtp);
            checks.Add(imap);
            var both = smtp.Successes > 0 && imap.Successes > 0;
            complete |= both;
            unstable |= both && (smtp.Unstable || imap.Unstable);
            sendOnly |= smtp.Successes > 0 && imap.Successes == 0;
        }

        if (complete && unstable)
        {
            evidence.Add("The connection is unstable: not every sample got through. Delta Chat retries, delivery may be delayed.");
            return Rate(Viability.Possible, evidence, checks);
        }

        if (complete)
        {
            return Rate(Viability.Likely, evidence, checks);
        }

        if (sendOnly)
        {
            evidence.Add("Sending works, receiving does not: read receipts may be missing.");
            return Rate(Viability.Possible, evidence, checks);
        }

        return Rate(Viability.Unlikely, evidence, checks);
    }

    public async Task<SendAttempt> SendAsync(OutgoingMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        using (await rpc.CallAsync("start_io", new object?[] { accountId }, cancellationToken).ConfigureAwait(false)) { }
        var contact = await ContactResolver.ResolveAsync(rpc, accountId, message.Recipient, cancellationToken).ConfigureAwait(false);
        var chat = await CallIntAsync("create_chat_by_contact_id", [accountId, contact], cancellationToken).ConfigureAwait(false);
        var id = await CallIntAsync("misc_send_text_message", [accountId, chat, message.Text], cancellationToken).ConfigureAwait(false);
        return new SendAttempt(Id, id.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<ChannelDeliveryState> GetStateAsync(SendAttempt attempt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        var id = int.Parse(attempt.Reference, NumberStyles.None, CultureInfo.InvariantCulture);
        using JsonDocument response = await rpc.CallAsync("get_message", new object?[] { accountId, id }, cancellationToken).ConfigureAwait(false);
        JsonElement message = response.RootElement.GetProperty("result");
        var state = message.GetProperty("state").GetInt32();
        var error = message.TryGetProperty("error", out JsonElement e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
        // The state comes from get_message (authoritative); the event log only adds when it happened.
        ChannelDeliveryStatus status = state switch
        {
            MessageStates.OutFailed => ChannelDeliveryStatus.Failed,
            MessageStates.OutDelivered => ChannelDeliveryStatus.Accepted,
            MessageStates.OutMdnReceived => ChannelDeliveryStatus.Confirmed,
            _ => ChannelDeliveryStatus.Pending,
        };
        return new ChannelDeliveryState(status, status == ChannelDeliveryStatus.Failed ? error ?? "Delta Chat gave up sending." : null)
        {
            AcceptedAt = events?.FirstSeen(accountId, id, MessageEventKind.Delivered),
            ConfirmedAt = events?.FirstSeen(accountId, id, MessageEventKind.Read),
        };
    }

    private async Task<EndpointCheck> CheckAsync(
        Transport transport, MailServerEndpoint endpoint, DnsEndPoint? socks, List<string> evidence, CancellationToken cancellationToken)
    {
        var results = new List<ProbeResult>(_samples);
        for (var i = 0; i < _samples; i++)
        {
            results.Add(socks is null
                ? await probe.ProbeAsync(endpoint, transport.ValidateCertificates, cancellationToken).ConfigureAwait(false)
                : await probe.ProbeViaSocks5Async(endpoint, transport.ValidateCertificates, socks, cancellationToken).ConfigureAwait(false));
        }

        var route = socks is null ? "direct" : $"socks5://{socks.Host}:{socks.Port}";
        var target = $"{endpoint.Protocol.ToString().ToUpperInvariant()} {endpoint.Host}:{endpoint.Port}";
        var where = $"{transport.Address} {target}" + (socks is null ? "" : $" via {route}");
        var ok = results.Where(r => r.IsReachable).ToList();
        var failed = results.Where(r => !r.IsReachable).ToList();
        FailureClass failure = failed.Count == 0 ? FailureClass.None : failed.GroupBy(FailureClassification.Classify)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;
        double? median = ok.Count == 0 ? null : Median([.. ok.Select(r => (r.ConnectTime ?? r.Elapsed).TotalMilliseconds)]);
        var check = new EndpointCheck(target, route, results.Count, ok.Count, failure, median);
        var counts = string.Create(CultureInfo.InvariantCulture, $"{ok.Count}/{results.Count} samples");

        if (failed.Count == 0)
        {
            evidence.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: reachable ({counts}, median {median:0} ms)"));
            return check;
        }

        Hypothesis top = Diagnosis.Rank(failed, []).First();
        evidence.Add(ok.Count == 0
            ? $"{where}: {top.Cause} ({counts}, failure class {check.Ooni}). {top.Evidence} Possible reasons: {top.Alternative}"
            : $"{where}: unstable, {counts} successful; error: {top.Cause} (failure class {check.Ooni}).");
        return check;
    }

    private static double Median(double[] values)
    {
        Array.Sort(values);
        var mid = values.Length / 2;
        return values.Length % 2 == 1 ? values[mid] : (values[mid - 1] + values[mid]) / 2;
    }

    /// <summary>Delta Chat stores a list of proxies, one per line; the first one is used.</summary>
    private async Task<Uri?> ReadActiveProxyAsync(CancellationToken cancellationToken)
    {
        using JsonDocument response = await rpc.CallAsync("batch_get_config",
            new object?[] { accountId, new[] { "proxy_enabled", "proxy_url" } }, cancellationToken).ConfigureAwait(false);
        JsonElement config = response.RootElement.GetProperty("result");
        if (String(config, "proxy_enabled") != "1")
        {
            return null;
        }

        var first = String(config, "proxy_url")?.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
        return first is not null && Uri.TryCreate(first, UriKind.Absolute, out Uri? uri) && uri.Host.Length > 0 ? uri : null;
    }

    private async Task<IReadOnlyList<Transport>> ListTransportsAsync(CancellationToken cancellationToken)
    {
        using JsonDocument response = await rpc.CallAsync("list_transports", new object?[] { accountId }, cancellationToken).ConfigureAwait(false);
        return [.. response.RootElement.GetProperty("result").EnumerateArray().Select(Transport.From)];
    }

    private Assessment Rate(Viability viability, IReadOnlyList<string> evidence, IReadOnlyList<EndpointCheck> checks) =>
        new(Id, DisplayName, viability, evidence) { Checks = checks };

    private async Task<int> CallIntAsync(string method, object?[] parameters, CancellationToken cancellationToken)
    {
        using JsonDocument response = await rpc.CallAsync(method, parameters, cancellationToken).ConfigureAwait(false);
        return response.RootElement.GetProperty("result").GetInt32();
    }

    private static string? String(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    /// <summary>One relay of the profile (EnteredLoginParam), converted to EmailPinger endpoints.</summary>
    internal sealed record Transport(string Address, MailServerEndpoint Imap, MailServerEndpoint Smtp, bool ValidateCertificates)
    {
        public static Transport From(JsonElement login)
        {
            var address = String(login, "addr") ?? "?";
            // Without an entered server Delta Chat uses autoconfiguration; chatmail relays use the address domain.
            var domain = address.Contains('@', StringComparison.Ordinal) ? address[(address.IndexOf('@', StringComparison.Ordinal) + 1)..] : address;
            return new Transport(
                address,
                Endpoint(String(login, "imapServer") ?? domain, Int(login, "imapPort") ?? 993, String(login, "imapSecurity"), MailProtocol.Imap),
                Endpoint(String(login, "smtpServer") ?? domain, Int(login, "smtpPort") ?? 465, String(login, "smtpSecurity"), MailProtocol.Smtp),
                String(login, "certificateChecks") != "acceptInvalidCertificates");
        }

        private static MailServerEndpoint Endpoint(string host, int port, string? security, MailProtocol protocol) => new()
        {
            Host = host,
            Port = port,
            Protocol = protocol,
            Country = "ZZ",
            Provider = "Delta Chat relay",
            Tls = security switch
            {
                "ssl" => TlsMode.Implicit,
                "starttls" => TlsMode.StartTls,
                "plain" => TlsMode.None,
                _ => port is 143 or 587 or 25 ? TlsMode.StartTls : TlsMode.Implicit,
            },
        };

        private static int? Int(JsonElement element, string name) =>
            element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number && value.GetInt32() > 0 ? value.GetInt32() : null;
    }
}
