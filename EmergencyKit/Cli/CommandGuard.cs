using System.ComponentModel;
using System.Text.Json;

namespace EmergencyKit.Cli;

/// <summary>Turns expected errors (configuration, RPC, files) into a message and exit code 3.</summary>
internal static class CommandGuard
{
    public static async Task<int> RunAsync(Func<Task<int>> run)
    {
        try
        {
            return await run().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or FormatException or IOException
            or JsonException or TimeoutException or ArgumentException or Win32Exception)
        {
            await Console.Error.WriteLineAsync(ex.Message).ConfigureAwait(false);
            return 3;
        }
    }
}
