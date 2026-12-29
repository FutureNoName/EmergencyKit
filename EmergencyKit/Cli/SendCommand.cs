using System.CommandLine;
using EmergencyKit.Channels;
using EmergencyKit.Delivery;
using EmergencyKit.DeltaChat;
using static EmergencyKit.Cli.KitOptions;

namespace EmergencyKit.Cli;

/// <summary><c>send</c>: analysis, rating, sending with verification and fallback.</summary>
internal static class SendCommand
{
    public static Command Create()
    {
        var to = new Option<string>("--to") { Description = "Recipient: display name, name, address or contact ID in the Delta Chat account.", Required = true };
        var text = new Option<string>("--text") { Description = "Message text.", Required = true };
        var acceptTimeout = new Option<int>("--accept-timeout") { Description = "Seconds until the server must accept the message, otherwise the next channel is used.", DefaultValueFactory = _ => 60 };
        var confirmTimeout = new Option<int>("--confirm-timeout") { Description = "Seconds to wait for the read receipt after acceptance.", DefaultValueFactory = _ => 60 };
        var pollMs = new Option<int>("--poll-ms") { Description = "Polling interval in milliseconds.", DefaultValueFactory = _ => 500 };
        var labReceiver = new Option<int?>("--lab-receiver")
        {
            Description = "Lab only: recipient account in the same accounts folder that marks the message as read (creates the read receipt).",
        };
        var command = new Command("send", "Analyzes, sends over the best suitable channel, checks the result and otherwise lists other options.")
        {
            Server, ServerFolder, Account, Catalog, ProbeTimeout, ProbeSamples, References, ReferenceName, Output, to, text, acceptTimeout, confirmTimeout, pollMs, labReceiver,
        };
        command.SetAction((parse, ct) => CommandGuard.RunAsync(() => RunAsync(
            parse,
            new OutgoingMessage(Guid.NewGuid(), parse.GetValue(to)!, parse.GetValue(text)!),
            new DeliveryPolicy(TimeSpan.FromSeconds(parse.GetValue(acceptTimeout)), TimeSpan.FromSeconds(parse.GetValue(confirmTimeout)),
                TimeSpan.FromMilliseconds(parse.GetValue(pollMs))),
            parse.GetValue(labReceiver),
            ct)));
        return command;
    }

    private static async Task<int> RunAsync(
        ParseResult parse, OutgoingMessage message, DeliveryPolicy policy, int? labReceiver, CancellationToken cancellationToken)
    {
        if (policy.AcceptTimeout <= TimeSpan.Zero || policy.ConfirmTimeout < TimeSpan.Zero || policy.PollInterval < TimeSpan.FromMilliseconds(50))
        {
            throw new ArgumentException("--accept-timeout must be > 0, --confirm-timeout ≥ 0 and --poll-ms ≥ 50.");
        }

        await using var rpc = new DeltaChatRpcProcess(ServerPath(parse));
        await using var events = new DeltaChatEventLog(rpc, TimeProvider.System);
        events.Start();
        var (pipeline, _) = await KitComposition.ComposeAsync(parse, rpc, events, labReceiver, cancellationToken).ConfigureAwait(false);
        KitReport report = await pipeline.SendAsync(message, policy, line => Console.WriteLine($"· {line}"), cancellationToken).ConfigureAwait(false);
        Console.WriteLine();
        Console.WriteLine(KitReportFormatter.FormatReport(report));
        await JsonLinesFile.AppendAsync(parse.GetValue(Output), report, cancellationToken).ConfigureAwait(false);
        return report.ExitCode;
    }
}
