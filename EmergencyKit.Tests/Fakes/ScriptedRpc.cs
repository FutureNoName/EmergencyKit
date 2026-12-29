using System.Text.Json;
using EmergencyKit.DeltaChat;

namespace EmergencyKit.Tests.Fakes;

/// <summary>Delta Chat RPC fake: answers per method from a dictionary and records the calls.</summary>
internal sealed class ScriptedRpc(Dictionary<string, Func<object?>> results) : IDeltaChatRpc
{
    public List<string> Calls { get; } = [];

    public Task<JsonDocument> CallAsync(string method, object? arguments = null, CancellationToken cancellationToken = default)
    {
        Calls.Add(method);
        var result = results.TryGetValue(method, out Func<object?>? factory) ? factory() : null;
        return Task.FromResult(JsonDocument.Parse(JsonSerializer.Serialize(new { jsonrpc = "2.0", id = 1, result })));
    }
}
