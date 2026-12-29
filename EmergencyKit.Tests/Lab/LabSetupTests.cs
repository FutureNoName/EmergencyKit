using System.Text.Json;
using EmergencyKit.Analysis;
using EmergencyKit.DeltaChat;
using EmergencyKit.Lab;

namespace EmergencyKit.Tests.Lab;

public class LabSetupTests
{
    [Fact]
    public async Task CreatesBothAccountsAndJoinsFromTheReceiverSide()
    {
        var rpc = new SetupRpc();
        LabSetupResult result = await new LabSetup(rpc, TimeProvider.System).RunAsync(
            new LabServer("127.0.0.1", "pw"), ("alice@ru.lab", "Alice"), ("bob@fr.lab", "Bob"), TimeSpan.FromSeconds(5), CancellationToken.None);

        Assert.Equal((1, 2), (result.Sender.Id, result.Receiver.Id));
        Assert.Contains("secure_join 2 invite", rpc.Calls);
        Assert.Equal(2, rpc.Calls.Count(c => c.StartsWith("add_or_update_transport", StringComparison.Ordinal)));
    }

    [Fact]
    public void LoginUsesImplicitTlsAndAcceptsTheLabCertificate()
    {
        Dictionary<string, object?> login = Assert.IsType<Dictionary<string, object?>>(new LabServer("127.0.0.1", "pw").LoginFor("alice@ru.lab"));
        Assert.Equal("ssl", login["imapSecurity"]);
        Assert.Equal(465, login["smtpPort"]);
        Assert.Equal("acceptInvalidCertificates", login["certificateChecks"]);
    }

    private sealed class SetupRpc : IDeltaChatRpc
    {
        private int _accounts;
        public List<string> Calls { get; } = [];

        public Task<JsonDocument> CallAsync(string method, object? arguments = null, CancellationToken cancellationToken = default)
        {
            var args = arguments as object?[] ?? [];
            Calls.Add(method + " " + string.Join(' ', args.Select(a => a is string or int ? a.ToString() : "…")));
            object? result = method switch
            {
                "add_account" => ++_accounts,
                "get_chat_securejoin_qr_code" => "invite",
                "get_contacts" => (int)args[0]! == 1
                    ? new[] { new { address = "bob@fr.lab", isKeyContact = true } }
                    : [new { address = "alice@ru.lab", isKeyContact = true }],
                _ => null,
            };
            return Task.FromResult(JsonDocument.Parse(JsonSerializer.Serialize(new { jsonrpc = "2.0", id = 1, result })));
        }
    }
}
