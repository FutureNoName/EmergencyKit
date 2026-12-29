using System.Text.Json;

namespace EmergencyKit.DeltaChat;

/// <summary>
/// Minimal JSON-RPC surface of deltachat-rpc-server. Lets the lab test run against a fake in unit tests.
/// </summary>
public interface IDeltaChatRpc
{
    Task<JsonDocument> CallAsync(string method, object? arguments = null, CancellationToken cancellationToken = default);
}
