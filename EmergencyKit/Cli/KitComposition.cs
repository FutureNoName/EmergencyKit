using System.CommandLine;
using EmergencyKit.Analysis;
using EmergencyKit.Channels;
using EmergencyKit.Channels.Catalog;
using EmergencyKit.Delivery;
using EmergencyKit.DeltaChat;
using EmergencyKit.Lab;
using static EmergencyKit.Cli.KitOptions;

namespace EmergencyKit.Cli;

/// <summary>Composition root: wires analysis and channels. Register further implemented channels in <see cref="BuildChannels"/>.</summary>
internal static class KitComposition
{
    /// <summary>Shared wiring of analysis and channels for all commands.</summary>
    public static async Task<(DeliveryPipeline Pipeline, LabReadReceiptChannel? Lab)> ComposeAsync(
        ParseResult parse, IDeltaChatRpc rpc, IMessageEvents events, int? labReceiver, CancellationToken cancellationToken)
    {
        var timeout = TimeSpan.FromSeconds(Math.Clamp(parse.GetValue(ProbeTimeout), 1, 60));
        var samples = parse.GetValue(ProbeSamples);
        if (samples is < 1 or > 20)
        {
            throw new ArgumentException("--probe-samples must be between 1 and 20.");
        }

        ChannelCatalog catalog = await ChannelCatalog.LoadAsync(parse.GetValue(Catalog)!.FullName, cancellationToken).ConfigureAwait(false);
        var tcp = new TcpReachability(timeout);
        var analyzer = new NetworkAnalyzer(
            [new InternetCheck(tcp, [.. parse.GetValue(References)!.Select(TcpReachability.Parse)], parse.GetValue(ReferenceName)!, timeout), new LocalNetworkCheck()],
            TimeProvider.System);
        var (channels, lab) = BuildChannels(rpc, events, parse.GetValue(Account), labReceiver, catalog, tcp, timeout, samples);
        return (new DeliveryPipeline(analyzer, channels, TimeProvider.System), lab);
    }

    /// <summary>
    /// Order matters only between channels with the same rating. Implemented channels come first; catalog
    /// entries only produce suggestions. A new channel (e.g. Matrix) is one more line here.
    /// </summary>
    private static (List<ICommunicationChannel> Channels, LabReadReceiptChannel? Lab) BuildChannels(IDeltaChatRpc rpc, IMessageEvents events,
        int account, int? labReceiver, ChannelCatalog catalog, ITcpReachability tcp, TimeSpan timeout, int samples)
    {
        IMessagingChannel deltaChat = new DeltaChatChannel(rpc, account, new PingerMailEndpointProbe(timeout), tcp, samples, events);
        LabReadReceiptChannel? lab = null;
        if (labReceiver is { } receiver)
        {
            if (receiver == account || receiver <= 0)
            {
                throw new ArgumentException("--lab-receiver must be an account other than --account.");
            }

            deltaChat = lab = new LabReadReceiptChannel(deltaChat, rpc, receiver, TimeProvider.System, events);
        }

        var channels = new List<ICommunicationChannel> { deltaChat };
        channels.AddRange(catalog.Channels.Select(entry => new GuidanceChannel(entry, tcp)));
        if (channels.GroupBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1) is { } duplicate)
        {
            throw new InvalidDataException($"Channel ID \"{duplicate.Key}\" is used twice (catalog and implemented channel).");
        }

        return (channels, lab);
    }
}
