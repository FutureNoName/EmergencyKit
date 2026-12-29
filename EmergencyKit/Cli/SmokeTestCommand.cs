using System.CommandLine;
using System.Text.Json;
using EmergencyKit.DeltaChat;

namespace EmergencyKit.Cli;

/// <summary>
/// <c>smoke-test</c>: the original end-to-end check. Sends one fixed, real message and waits until the server accepted it.
/// It used to run when the program was started without a command.
/// </summary>
internal static class SmokeTestCommand
{
    private const string Text = "This is some text!";

    public static Command Create()
    {
        var to = new Option<string>("--to") { Description = "Recipient: display name, name, address or contact ID in the Delta Chat account.", Required = true };
        var command = new Command("smoke-test", "Immediately sends a real test message with a fixed text.")
        {
            KitOptions.Server, KitOptions.ServerFolder, KitOptions.Account, to,
        };
        command.SetAction((parse, ct) => CommandGuard.RunAsync(() => RunAsync(
            KitOptions.ServerPath(parse), parse.GetValue(KitOptions.Account), parse.GetValue(to)!, ct)));
        return command;
    }

    private static async Task<int> RunAsync(string serverPath, int account, string recipient, CancellationToken cancellationToken)
    {
        await using var rpc = new DeltaChatRpcProcess(serverPath);
        using (await rpc.CallAsync("start_io", new object?[] { account }, cancellationToken).ConfigureAwait(false)) { }
        using (JsonDocument info = await rpc.CallAsync("get_account_info", new object?[] { account }, cancellationToken).ConfigureAwait(false))
        {
            Console.WriteLine($"Account info: {info.RootElement.GetRawText()}");
        }

        var contact = await ContactResolver.ResolveAsync(rpc, account, recipient, cancellationToken).ConfigureAwait(false);
        var message = await rpc.SendTextMessageToContactAsync(account, contact, Text).ConfigureAwait(false);
        await rpc.WaitUntilMessagesSentAsync(account, [message], TimeSpan.FromSeconds(60), cancellationToken).ConfigureAwait(false);
        Console.WriteLine($"Message {message} was accepted by the server.");
        return 0;
    }
}
