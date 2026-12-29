using System.CommandLine;
using EmergencyKit.Channels;
using EmergencyKit.DeltaChat;
using static EmergencyKit.Cli.KitOptions;

namespace EmergencyKit.Cli;

/// <summary><c>check</c>: measures the network and rates all channels. Sends nothing.</summary>
internal static class CheckCommand
{
    public static Command Create()
    {
        var command = new Command("check", "Measures the network and rates all channels without sending.")
        {
            Server, ServerFolder, Account, Catalog, ProbeTimeout, ProbeSamples, References, ReferenceName, Output,
        };
        command.SetAction((parse, ct) => CommandGuard.RunAsync(() => RunAsync(parse, ct)));
        return command;
    }

    private static async Task<int> RunAsync(ParseResult parse, CancellationToken cancellationToken)
    {
        await using var rpc = new DeltaChatRpcProcess(ServerPath(parse));
        await using var events = new DeltaChatEventLog(rpc, TimeProvider.System);
        events.Start();
        var (pipeline, _) = await KitComposition.ComposeAsync(parse, rpc, events, null, cancellationToken).ConfigureAwait(false);
        var (snapshot, assessments) = await pipeline.AssessAsync(_ => { }, cancellationToken).ConfigureAwait(false);
        Console.WriteLine(KitReportFormatter.FormatAssessment(snapshot, assessments));
        await JsonLinesFile.AppendAsync(parse.GetValue(Output), new { snapshot, assessments }, cancellationToken).ConfigureAwait(false);
        return assessments.Any(a => a.Viability >= Viability.Possible) ? 0 : 2;
    }
}
