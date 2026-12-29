using EmergencyKit.Analysis;
using EmergencyKit.Cli;

namespace EmergencyKit.Tests.Cli;

public class LabTestCommandTests
{
    [Fact]
    public async Task InvalidProxyIsAUsageError()
    {
        var exitCode = await LabTestCommand.Create().Parse(["--sender", "1", "--to", "x", "--proxy", "not a uri"]).InvokeAsync();
        Assert.NotEqual(0, exitCode);
    }

    [Fact]
    public async Task RemoteReceiverProxyIsRejectedBeforeStartingTheServer()
    {
        var exitCode = await LabTestCommand.Create().Parse(
            ["--server", "/nonexistent", "--sender", "1", "--receiver", "2", "--to", "x", "--receiver-proxy", "socks5://10.0.0.1:1080"]).InvokeAsync();
        Assert.Equal(3, exitCode);
    }
}
