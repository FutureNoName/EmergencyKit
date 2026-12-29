using System.Text.Json;
using EmergencyKit.Analysis;
using EmergencyKit.DeltaChat;
using EmergencyKit.Lab.Measurement;

namespace EmergencyKit.Tests.Lab;

public class DeliveryTestTests
{
    [Fact]
    public async Task SetsProxyMeasuresArrivalAndRestoresPreviousSettings()
    {
        var rpc = new FakeRpc();
        var options = new DeliveryTestOptions(
            5, "Bob", 6, new Uri("socks5://127.0.0.1:25300"), "clean",
            TimeSpan.FromSeconds(10), TimeSpan.Zero, TimeSpan.FromMilliseconds(50), KeepProxy: false);

        DeliveryReport report = await new DeliveryTest(rpc, TimeProvider.System).RunAsync(options, _ => { }, CancellationToken.None);

        Assert.Equal(DeliveryOutcome.Delivered, report.Outcome);
        Assert.NotNull(report.ReceivedAfter);
        Assert.Contains("set_config 5 proxy_url socks5://127.0.0.1:25300", rpc.Calls);
        Assert.Contains("set_config 5 proxy_enabled 1", rpc.Calls);
        // Previous values (none) are written back after the test.
        Assert.Equal("set_config 5 proxy_enabled ", rpc.Calls.Last(c => c.StartsWith("set_config", StringComparison.Ordinal)));
        Assert.Contains(rpc.Calls, c => c.StartsWith("search_messages 6 " + report.Token, StringComparison.Ordinal));
    }

    [Fact]
    public async Task UnknownContactFailsBeforeTouchingTheProxy()
    {
        var rpc = new FakeRpc();
        var options = new DeliveryTestOptions(
            5, "Nobody", null, new Uri("socks5://127.0.0.1:25300"), "x",
            TimeSpan.FromSeconds(1), TimeSpan.Zero, TimeSpan.FromMilliseconds(50), KeepProxy: false);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => new DeliveryTest(rpc, TimeProvider.System).RunAsync(options, _ => { }, CancellationToken.None));
        Assert.DoesNotContain(rpc.Calls, c => c.StartsWith("set_config", StringComparison.Ordinal));
    }

    /// <summary>Scripted Delta Chat: message is pending for two polls, then delivered and visible to the receiver.</summary>
    private sealed class FakeRpc : IDeltaChatRpc
    {
        private int _polls;
        public List<string> Calls { get; } = [];

        public Task<JsonDocument> CallAsync(string method, object? arguments = null, CancellationToken cancellationToken = default)
        {
            var args = (object?[])arguments!;
            Calls.Add(method + " " + string.Join(' ', args.Select(a => a?.ToString())));
            object? result = method switch
            {
                "get_contacts" => new[] { new { id = 11, displayName = "Bob", name = "", address = "b@example.org" } },
                "get_config" => null,
                "create_chat_by_contact_id" => 12,
                "misc_send_text_message" => 99,
                "get_message" => new { state = ++_polls < 3 ? MessageStates.OutPending : MessageStates.OutDelivered, error = (string?)null },
                "get_connectivity" => 4000,
                "search_messages" => _polls < 3 ? [] : new[] { 100 },
                _ => null,
            };
            return Task.FromResult(JsonDocument.Parse(JsonSerializer.Serialize(new { jsonrpc = "2.0", id = 1, result })));
        }
    }
}
