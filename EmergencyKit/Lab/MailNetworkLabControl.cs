using System.Diagnostics;

namespace EmergencyKit.Lab;

/// <summary>
/// Calls the MailNetworkLab CLI (<c>control --state … --id … --enabled …</c>); the running proxy picks the change
/// up from the state file. A <c>.dll</c> is started with <c>dotnet</c>.
/// </summary>
public sealed class MailNetworkLabControl(string labPath, string statePath) : ILabControl
{
    public async Task SetAsync(string ruleId, bool enabled, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo
        {
            FileName = labPath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? "dotnet" : labPath,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        if (start.FileName == "dotnet")
        {
            start.ArgumentList.Add(labPath);
        }

        foreach (var arg in new[] { "control", "--state", statePath, "--id", ruleId, "--enabled", enabled ? "true" : "false" })
        {
            start.ArgumentList.Add(arg);
        }

        using Process process = Process.Start(start) ?? throw new InvalidOperationException($"{labPath} could not be started.");
        Task<string> output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        Task<string> error = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"MailNetworkLab control for rule \"{ruleId}\" exited with {process.ExitCode}: {(await error.ConfigureAwait(false)).Trim()} {(await output.ConfigureAwait(false)).Trim()}");
        }
    }
}
