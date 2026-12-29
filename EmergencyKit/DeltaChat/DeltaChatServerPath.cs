using System.Runtime.InteropServices;

namespace EmergencyKit.DeltaChat;

/// <summary>
/// Where the kit looks for <c>deltachat-rpc-server</c>: <c>--server</c> (file) or <c>--server-folder</c>, then the
/// environment variable, then the system's search path.
/// </summary>
public static class DeltaChatServerPath
{
    public const string EnvironmentVariable = "DELTACHAT_RPC_SERVER";

    /// <summary>Without the environment variable only the file name, so the system searches its PATH.</summary>
    public static string Default => Environment.GetEnvironmentVariable(EnvironmentVariable) ?? FileName;

    /// <summary>File name of the server on this operating system.</summary>
    public static string FileName => OperatingSystem.IsWindows() ? "deltachat-rpc-server.exe" : "deltachat-rpc-server";

    /// <summary>Folder of the npm package below the folder in which <c>npm install</c> ran.</summary>
    public static string PackageFolder => Path.Combine("node_modules", "@deltachat", $"stdio-rpc-server-{Platform}-{Architecture}");

    private static string Platform => OperatingSystem.IsWindows() ? "win32" : OperatingSystem.IsMacOS() ? "darwin" : "linux";

    private static string Architecture => RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant();

    /// <exception cref="InvalidOperationException">Both values are set, or the folder does not contain the server.</exception>
    public static string Resolve(string? file, string? folder)
    {
        if (folder is null)
        {
            return file ?? Default;
        }

        if (file is not null)
        {
            throw new InvalidOperationException("--server and --server-folder cannot be combined. Please use only one of them.");
        }

        return FindIn(folder);
    }

    /// <summary>Accepts the folder with the server itself and the folder that contains <c>node_modules</c>.</summary>
    private static string FindIn(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            throw new InvalidOperationException("--server-folder needs a folder.");
        }

        var root = Path.GetFullPath(folder);
        string[] candidates = [Path.Combine(root, FileName), Path.Combine(root, PackageFolder, FileName)];
        return candidates.FirstOrDefault(File.Exists) ?? throw new InvalidOperationException(
            $"{FileName} was not found in \"{root}\". Searched: {string.Join("; ", candidates)}");
    }
}
