using System.CommandLine;
using EmergencyKit.DeltaChat;
using EmergencyKit.Lab;
using EmergencyKit.Lab.Series;
using static EmergencyKit.Cli.KitOptions;

namespace EmergencyKit.Cli;

/// <summary><c>lab-series</c>: repeated sends under MailNetworkLab rules with control runs, for the evaluation.</summary>
internal static class LabSeriesCommand
{
    public static Command Create()
    {
        var to = new Option<string>("--to") { Description = "Recipient: display name, name, address or contact ID in the Delta Chat account.", Required = true };
        var plan = new Option<FileInfo>("--plan") { Description = "Measurement plan (JSON), see README.", Required = true };
        var seriesReceiver = new Option<int>("--lab-receiver") { Description = "Recipient account in the same accounts folder.", Required = true };
        var labControl = new Option<FileInfo>("--lab-control") { Description = "MailNetworkLab.dll or executable.", Required = true };
        var labState = new Option<FileInfo>("--state") { Description = "State file of the running MailNetworkLab proxy.", Required = true };
        var results = new Option<FileInfo>("--results") { Description = "JSONL file, one line per run (appended).", Required = true };
        var summary = new Option<FileInfo?>("--summary") { Description = "Markdown summary. Default: next to --results with the extension .md." };
        var command = new Command("lab-series", "Lab only: repeated sends under MailNetworkLab rules with control runs, results as JSONL and Markdown.")
        {
            Server, ServerFolder, Account, Catalog, ProbeTimeout, ProbeSamples, References, ReferenceName, to, plan, seriesReceiver, labControl, labState, results, summary,
        };
        command.SetAction((parse, ct) => CommandGuard.RunAsync(() => RunAsync(parse, parse.GetValue(to)!, parse.GetValue(plan)!, parse.GetValue(seriesReceiver),
            parse.GetValue(labControl)!, parse.GetValue(labState)!, parse.GetValue(results)!, parse.GetValue(summary), ct)));
        return command;
    }

    private static async Task<int> RunAsync(ParseResult parse, string to, FileInfo planFile, int receiver, FileInfo labControl,
        FileInfo labState, FileInfo results, FileInfo? summary, CancellationToken cancellationToken)
    {
        SeriesPlan plan = await SeriesPlan.LoadAsync(planFile.FullName, cancellationToken).ConfigureAwait(false);
        if (!labControl.Exists)
        {
            throw new ArgumentException($"--lab-control {labControl.FullName} does not exist.");
        }

        if (!labState.Exists)
        {
            throw new ArgumentException($"--state {labState.FullName} does not exist.");
        }

        FileInfo summaryFile = summary ?? new FileInfo(Path.ChangeExtension(results.FullName, ".md"));
        var name = $"{Path.GetFileNameWithoutExtension(planFile.Name)}-{DateTimeOffset.UtcNow:yyyyMMdd'T'HHmmss'Z'}";

        await using var rpc = new DeltaChatRpcProcess(ServerPath(parse));
        await using var events = new DeltaChatEventLog(rpc, TimeProvider.System);
        events.Start();
        var (pipeline, lab) = await KitComposition.ComposeAsync(parse, rpc, events, receiver, cancellationToken).ConfigureAwait(false);
        var target = new DeltaChatSeriesTarget(rpc, parse.GetValue(Account), to, pipeline, lab!, TimeProvider.System);
        var runner = new SeriesRunner(target, new MailNetworkLabControl(labControl.FullName, labState.FullName), TimeProvider.System, Console.WriteLine);

        IReadOnlyList<SeriesRun> runs = await runner.RunAsync(plan, name,
            run => JsonLinesFile.AppendAsync(results, run, cancellationToken),
            cancellationToken).ConfigureAwait(false);
        await File.WriteAllTextAsync(summaryFile.FullName, SeriesSummary.Format(runs), cancellationToken).ConfigureAwait(false);
        if (events.Fault is { } fault)
        {
            await Console.Error.WriteLineAsync($"Event stream stopped ({fault.Message}); some times come from polling.").ConfigureAwait(false);
        }

        Console.WriteLine($"{runs.Count} runs → {results.FullName}, summary → {summaryFile.FullName}");
        return 0;
    }
}
