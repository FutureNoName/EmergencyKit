using System.Text.Json;
using System.Text.Json.Serialization;

namespace EmergencyKit.Cli;

/// <summary>Appends one JSON line per result, so several runs can be collected in one file.</summary>
internal static class JsonLinesFile
{
    private static readonly JsonSerializerOptions s_jsonOptions = new() { Converters = { new JsonStringEnumConverter() } };

    public static Task AppendAsync(FileInfo? file, object value, CancellationToken cancellationToken) =>
        file is null
            ? Task.CompletedTask
            : File.AppendAllTextAsync(file.FullName, JsonSerializer.Serialize(value, value.GetType(), s_jsonOptions) + Environment.NewLine, cancellationToken);
}
