using System.CommandLine;
using EmergencyKit.DeltaChat;

namespace EmergencyKit.Cli;

/// <summary>Options shared by several commands.</summary>
internal static class KitOptions
{
    public static readonly Option<string?> Server = new("--server")
    {
        Description = "Path to the deltachat-rpc-server file. Default: environment variable DELTACHAT_RPC_SERVER, otherwise deltachat-rpc-server from the PATH.",
    };

    public static readonly Option<string?> ServerFolder = new("--server-folder")
    {
        Description = "Folder that contains deltachat-rpc-server itself or the node_modules folder it is installed in. Used instead of the default path; not together with --server.",
    };

    /// <summary>The server file chosen with <see cref="Server"/> or <see cref="ServerFolder"/>, otherwise the default.</summary>
    public static string ServerPath(ParseResult parse) =>
        DeltaChatServerPath.Resolve(parse.GetValue(Server), parse.GetValue(ServerFolder));

    public static readonly Option<int> Account = new("--account") { Description = "Delta Chat account ID used for sending.", Required = true };

    public static readonly Option<FileInfo> Catalog = new("--catalog")
    {
        Description = "Channel catalog with tools that are only described. Default: channels.json next to the application.",
        DefaultValueFactory = _ => new FileInfo(Path.Combine(AppContext.BaseDirectory, "channels.json")),
    };

    public static readonly Option<int> ProbeTimeout = new("--probe-timeout") { Description = "Timeout per measurement in seconds.", DefaultValueFactory = _ => 5 };

    public static readonly Option<int> ProbeSamples = new("--probe-samples")
    {
        Description = "Samples per server; if they differ, the connection counts as unstable.",
        DefaultValueFactory = _ => 2,
    };

    public static readonly Option<string[]> References = new("--reference")
    {
        Description = "Reference endpoints (IP:port) for the internet check; can be repeated.",
        DefaultValueFactory = _ => ["1.1.1.1:443", "9.9.9.9:443"],
        AllowMultipleArgumentsPerToken = true,
    };

    public static readonly Option<string> ReferenceName = new("--reference-name")
    {
        Description = "Name used for the DNS check.",
        DefaultValueFactory = _ => "example.org",
    };

    public static readonly Option<FileInfo?> Output = new("--output") { Description = "Append the result to this file as a JSON line." };
}
