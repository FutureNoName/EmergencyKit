using System.CommandLine;
using System.CommandLine.Parsing;
using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using EmergencyKit.DeltaChat;
using EmergencyKit.Lab.Measurement;

namespace EmergencyKit.Cli;

/// <summary>
/// <c>EmergencyKit lab-test</c>: sends one test message through MailNetworkLab's local proxy and reports
/// how Delta Chat reacts (accepted, delayed, failed, timed out).
/// </summary>
public static class LabTestCommand
{
    public const string Name = "lab-test";

    private static readonly JsonSerializerOptions s_jsonOptions = new() { WriteIndented = false };

    public static Command Create()
    {
        var sender = new Option<int>("--sender") { Description = "Account ID of the sender (runs through the proxy).", Required = true };
        var to = new Option<string>("--to") { Description = "Recipient contact in the sender account: display name, name, address or contact ID.", Required = true };
        var receiver = new Option<int?>("--receiver") { Description = "Optional: account ID of the recipient in the same accounts folder. Measures arrival automatically." };
        var proxy = new Option<Uri?>("--proxy")
        {
            Description = "Proxy for the sender. Default: socks5://127.0.0.1:25300. --no-proxy changes nothing.",
            DefaultValueFactory = _ => new Uri("socks5://127.0.0.1:25300"),
            CustomParser = ParseUri,
        };
        var receiverProxy = new Option<Uri?>("--receiver-proxy")
        {
            Description = "Optional: proxy for the recipient, e.g. socks5://127.0.0.1:25301 (MailNetworkLab --listen-b).",
            CustomParser = ParseUri,
        };
        var noProxy = new Option<bool>("--no-proxy") { Description = "Leave the sender's proxy settings alone (control measurement)." };
        var keepProxy = new Option<bool>("--keep-proxy") { Description = "Keep the proxy active after the test, e.g. to keep watching in Delta Chat." };
        var label = new Option<string>("--label") { Description = "Name of the measurement, e.g. clean or send-cut.", DefaultValueFactory = _ => "test" };
        var timeout = new Option<int>("--timeout") { Description = "Maximum waiting time in seconds.", DefaultValueFactory = _ => 120 };
        var connectWait = new Option<int>("--connect-wait") { Description = "Seconds to wait for a connection before sending (0 = send immediately).", DefaultValueFactory = _ => 15 };
        var pollMs = new Option<int>("--poll-ms") { Description = "Polling interval in milliseconds.", DefaultValueFactory = _ => 250 };
        var output = new Option<FileInfo?>("--output") { Description = "Append the result to this file as a JSON line." };

        var command = new Command(Name, "Sends a marked test message through the local MailNetworkLab and measures how Delta Chat behaves.")
        {
            KitOptions.Server, KitOptions.ServerFolder, sender, to, receiver, proxy, receiverProxy, noProxy, keepProxy, label, timeout, connectWait, pollMs, output,
        };

        command.SetAction(async (parse, cancellationToken) =>
        {
            var options = new DeliveryTestOptions(
                parse.GetValue(sender),
                parse.GetValue(to)!,
                parse.GetValue(receiver),
                parse.GetValue(noProxy) ? null : parse.GetValue(proxy),
                parse.GetValue(label)!,
                TimeSpan.FromSeconds(parse.GetValue(timeout)),
                TimeSpan.FromSeconds(parse.GetValue(connectWait)),
                TimeSpan.FromMilliseconds(parse.GetValue(pollMs)),
                parse.GetValue(keepProxy),
                parse.GetValue(receiverProxy));

            IReadOnlyList<string> errors = options.Validate();
            if (errors.Count > 0)
            {
                foreach (var error in errors)
                {
                    await Console.Error.WriteLineAsync(error).ConfigureAwait(false);
                }

                return 3;
            }

            try
            {
                await using var rpc = new DeltaChatRpcProcess(KitOptions.ServerPath(parse));
                DeliveryReport report = await new DeliveryTest(rpc, TimeProvider.System).RunAsync(options, Console.WriteLine, cancellationToken);
                Console.WriteLine();
                Console.WriteLine(Format(report));
                if (parse.GetValue(output) is { } file)
                {
                    await File.AppendAllTextAsync(file.FullName, JsonSerializer.Serialize(report, s_jsonOptions) + Environment.NewLine, cancellationToken);
                }

                return report.ExitCode;
            }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
            {
                await Console.Error.WriteLineAsync(ex.Message).ConfigureAwait(false);
                return 3;
            }
        });

        return command;
    }

    /// <summary>System.CommandLine has no built-in Uri conversion; this one also reports a readable error.</summary>
    private static Uri? ParseUri(ArgumentResult result)
    {
        var text = result.Tokens.Count > 0 ? result.Tokens[0].Value : string.Empty;
        if (Uri.TryCreate(text, UriKind.Absolute, out Uri? uri))
        {
            return uri;
        }

        result.AddError($"\"{text}\" is not a valid proxy address, e.g. socks5://127.0.0.1:25300.");
        return null;
    }

    /// <summary>Human-readable report: timeline first, then a one-line verdict.</summary>
    public static string Format(DeliveryReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        CultureInfo culture = CultureInfo.InvariantCulture;
        var lines = new List<string> { $"Measurement \"{report.Label}\" (message {report.MessageId}, token {report.Token})" };
        lines.AddRange(report.Events.Select(e =>
            string.Create(culture, $"  +{e.Elapsed.TotalSeconds,7:0.00} s  {e.Source,-10} {e.Value}")));

        lines.Add(report.Outcome switch
        {
            DeliveryOutcome.Delivered => report.ReceivedAfter is { } received
                ? string.Create(culture, $"Result: delivered. Accepted by the server after {report.AcceptedAfter!.Value.TotalSeconds:0.00} s, at the recipient after {received.TotalSeconds:0.00} s.")
                : string.Create(culture, $"Result: accepted by the server after {report.AcceptedAfter!.Value.TotalSeconds:0.00} s."),
            DeliveryOutcome.Failed => $"Result: failed. {report.Error}",
            _ => report.AcceptedAfter is { } accepted
                ? string.Create(culture, $"Result: timed out. The server accepted after {accepted.TotalSeconds:0.00} s, but the message did not reach the recipient.")
                : "Result: timed out. Delta Chat could not hand over the message; it stays in the queue.",
        });
        return string.Join(Environment.NewLine, lines);
    }
}
