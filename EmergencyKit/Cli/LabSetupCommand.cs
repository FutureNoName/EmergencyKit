using System.CommandLine;
using System.ComponentModel;
using System.Globalization;
using System.Net;
using EmergencyKit.DeltaChat;
using EmergencyKit.Lab;

namespace EmergencyKit.Cli;

/// <summary><c>lab-setup</c>: creates two accounts on the local lab mail servers, joined as encrypted contacts.</summary>
public static class LabSetupCommand
{
    public const string Name = "lab-setup";

    public static Command Create()
    {
        var host = new Option<string>("--host") { Description = "Address of the lab mail servers; loopback only.", DefaultValueFactory = _ => "127.0.0.1" };
        var password = new Option<string>("--password")
        {
            Description = "Password of the lab users (same as MNL_PASSWORD in setup-linux.sh).",
            DefaultValueFactory = _ => Environment.GetEnvironmentVariable("MNL_PASSWORD") ?? "lab-password-1",
        };
        var sender = new Option<string>("--sender-addr") { DefaultValueFactory = _ => "alice@ru.lab", Description = "Address of the sender (side A)." };
        var receiver = new Option<string>("--receiver-addr") { DefaultValueFactory = _ => "bob@fr.lab", Description = "Address of the recipient (side B)." };
        var command = new Command(Name, "Creates two Delta Chat accounts on the local lab mail servers and connects them with SecureJoin.")
        {
            KitOptions.Server, KitOptions.ServerFolder, host, password, sender, receiver,
        };
        command.SetAction(async (parse, cancellationToken) =>
        {
            var hostName = parse.GetValue(host)!;
            if (!IPAddress.TryParse(hostName, out IPAddress? address) || !IPAddress.IsLoopback(address))
            {
                await Console.Error.WriteLineAsync("--host must be a loopback address; the connection to the lab servers accepts invalid certificates.").ConfigureAwait(false);
                return 3;
            }

            try
            {
                await using var rpc = new DeltaChatRpcProcess(KitOptions.ServerPath(parse));
                var a = parse.GetValue(sender)!;
                var b = parse.GetValue(receiver)!;
                LabSetupResult result = await new LabSetup(rpc, TimeProvider.System).RunAsync(
                    new LabServer(hostName, parse.GetValue(password)!), (a, "Alice (A)"), (b, "Bob (B)"), TimeSpan.FromSeconds(60), cancellationToken);
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"Sender {result.Sender.Address}: account {result.Sender.Id}; recipient {result.Receiver.Address}: account {result.Receiver.Id}; connected after {result.JoinedAfter.TotalSeconds:0.0} s."));
                Console.WriteLine($"Continue with: lab-test --sender {result.Sender.Id} --receiver {result.Receiver.Id} --to \"{result.Receiver.DisplayName}\"");
                return 0;
            }
            catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or Win32Exception)
            {
                await Console.Error.WriteLineAsync(ex.Message).ConfigureAwait(false);
                return 3;
            }
        });
        return command;
    }
}
