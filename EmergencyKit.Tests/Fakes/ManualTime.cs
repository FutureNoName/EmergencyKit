namespace EmergencyKit.Tests.Fakes;

/// <summary>Time that only moves when a test says so. Task.Delay(0) completes at once, so polling loops run synchronously.</summary>
internal sealed class ManualTime : TimeProvider
{
    private long _ticks;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => _ticks;

    public void Advance(TimeSpan by) => _ticks += by.Ticks;
}
