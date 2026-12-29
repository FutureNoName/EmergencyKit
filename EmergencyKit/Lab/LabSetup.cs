using System.Text.Json;
using EmergencyKit.DeltaChat;

namespace EmergencyKit.Lab;

/// <summary>
/// Creates two Delta Chat accounts on MailNetworkLab's local mail servers and connects them with a
/// SecureJoin invite, so both have each other as an end-to-end encrypted contact.
/// </summary>
public sealed class LabSetup(IDeltaChatRpc rpc, TimeProvider time)
{
    public async Task<LabSetupResult> RunAsync(
        LabServer server, (string Address, string Name) sender, (string Address, string Name) receiver,
        TimeSpan timeout, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(server);
        LabAccount a = await CreateAsync(server, sender.Address, sender.Name, cancellationToken);
        LabAccount b = await CreateAsync(server, receiver.Address, receiver.Name, cancellationToken);

        using JsonDocument qr = await rpc.CallAsync("get_chat_securejoin_qr_code", new object?[] { a.Id, null }, cancellationToken);
        var invite = qr.RootElement.GetProperty("result").GetString()!;
        var start = time.GetTimestamp();
        using (await rpc.CallAsync("secure_join", new object?[] { b.Id, invite }, cancellationToken)) { }

        while (time.GetElapsedTime(start) < timeout)
        {
            if (await HasKeyContactAsync(a.Id, b.Address, cancellationToken) && await HasKeyContactAsync(b.Id, a.Address, cancellationToken))
            {
                return new LabSetupResult(a, b, time.GetElapsedTime(start));
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), time, cancellationToken);
        }

        throw new TimeoutException($"SecureJoin between {a.Address} and {b.Address} did not finish within {timeout}. Are the mail servers and the lab proxy (links) running?");
    }

    private async Task<LabAccount> CreateAsync(LabServer server, string address, string name, CancellationToken cancellationToken)
    {
        using JsonDocument created = await rpc.CallAsync("add_account", null, cancellationToken);
        var id = created.RootElement.GetProperty("result").GetInt32();
        using (await rpc.CallAsync("set_config", new object?[] { id, "displayname", name }, cancellationToken)) { }
        using (await rpc.CallAsync("add_or_update_transport", new object?[] { id, server.LoginFor(address) }, cancellationToken)) { }
        using (await rpc.CallAsync("start_io", new object?[] { id }, cancellationToken)) { }
        return new LabAccount(id, address, name);
    }

    private async Task<bool> HasKeyContactAsync(int account, string address, CancellationToken cancellationToken)
    {
        using JsonDocument response = await rpc.CallAsync("get_contacts", new object?[] { account, 0, null }, cancellationToken);
        return response.RootElement.GetProperty("result").EnumerateArray().Any(contact =>
            string.Equals(contact.GetProperty("address").GetString(), address, StringComparison.OrdinalIgnoreCase)
            && contact.TryGetProperty("isKeyContact", out JsonElement key) && key.ValueKind == JsonValueKind.True);
    }
}
