using System.Globalization;
using System.Text.Json;

namespace EmergencyKit.DeltaChat;

/// <summary>Finds a contact id from a display name, name, address or numeric id.</summary>
public static class ContactResolver
{
    public static async Task<int> ResolveAsync(IDeltaChatRpc rpc, int account, string contact, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rpc);
        ArgumentNullException.ThrowIfNull(contact);
        if (int.TryParse(contact, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
        {
            return id;
        }

        using JsonDocument response = await rpc.CallAsync("get_contacts", new object?[] { account, 0, null }, cancellationToken).ConfigureAwait(false);
        List<Contact> contacts = response.RootElement.GetProperty("result").Deserialize<List<Contact>>() ?? [];
        Contact? match = contacts.FirstOrDefault(c =>
            string.Equals(c.DisplayName, contact, StringComparison.OrdinalIgnoreCase)
            || string.Equals(c.Name, contact, StringComparison.OrdinalIgnoreCase)
            || string.Equals(c.Address, contact, StringComparison.OrdinalIgnoreCase));

        if (match is not null)
        {
            return match.Id;
        }

        // get_contacts with flags 0 only lists key contacts; plain address contacts are found by address.
        if (contact.Contains('@', StringComparison.Ordinal))
        {
            using JsonDocument byAddress = await rpc.CallAsync("lookup_contact_id_by_addr", new object?[] { account, contact }, cancellationToken).ConfigureAwait(false);
            JsonElement found = byAddress.RootElement.GetProperty("result");
            if (found.ValueKind == JsonValueKind.Number)
            {
                return found.GetInt32();
            }
        }

        throw new InvalidOperationException(
            $"Contact \"{contact}\" was not found in account {account}. Allowed are display name, name, address or contact ID.");
    }
}
