using EmergencyKit.Analysis;
using EmergencyKit.Lab.Measurement;

namespace EmergencyKit.Tests.Lab;

public class DeliveryTestOptionsTests
{
    private static DeliveryTestOptions Valid() => new(
        5, "Bob", null, new Uri("socks5://127.0.0.1:25300"), "clean",
        TimeSpan.FromSeconds(60), TimeSpan.Zero, TimeSpan.FromMilliseconds(250), KeepProxy: false);

    [Fact]
    public void DefaultsAreValid() => Assert.Empty(Valid().Validate());

    [Fact]
    public void RemoteProxyIsRejected() =>
        Assert.Single((Valid() with { ProxyUrl = new Uri("socks5://10.0.0.5:1080") }).Validate());

    [Fact]
    public void ReceiverProxyNeedsReceiver() =>
        Assert.Single((Valid() with { ReceiverProxyUrl = new Uri("socks5://127.0.0.1:25301") }).Validate());

    [Fact]
    public void ReceiverMustDifferFromSender() =>
        Assert.Single((Valid() with { ReceiverAccount = 5 }).Validate());
}
