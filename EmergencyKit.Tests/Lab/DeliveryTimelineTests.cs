using EmergencyKit.Analysis;
using EmergencyKit.DeltaChat;
using EmergencyKit.Lab.Measurement;

namespace EmergencyKit.Tests.Lab;

public class DeliveryTimelineTests
{
    [Fact]
    public void AcceptedMessageWithoutReceiverIsDelivered()
    {
        var timeline = new DeliveryTimeline(expectsReceiver: false);
        timeline.ObserveState(TimeSpan.FromSeconds(0.1), MessageStates.OutPending, null);
        timeline.ObserveState(TimeSpan.FromSeconds(2.5), MessageStates.OutDelivered, null);

        DeliveryReport report = timeline.ToReport("clean", "mnl-x", 7);

        Assert.Equal(DeliveryOutcome.Delivered, report.Outcome);
        Assert.Equal(TimeSpan.FromSeconds(2.5), report.AcceptedAfter);
        Assert.Equal(0, report.ExitCode);
    }

    [Fact]
    public void AcceptedButNotReceivedIsTimeoutWhenReceiverIsExpected()
    {
        var timeline = new DeliveryTimeline(expectsReceiver: true);
        timeline.ObserveState(TimeSpan.FromSeconds(1), MessageStates.OutDelivered, null);

        Assert.False(timeline.IsComplete);
        Assert.Equal(DeliveryOutcome.TimedOut, timeline.ToReport("receive-cut", "t", 1).Outcome);

        timeline.ObserveArrival(TimeSpan.FromSeconds(4));
        Assert.Equal(DeliveryOutcome.Delivered, timeline.ToReport("receive-cut", "t", 1).Outcome);
    }

    [Fact]
    public void FailedStateKeepsDeltaChatError()
    {
        var timeline = new DeliveryTimeline(expectsReceiver: true);
        timeline.ObserveState(TimeSpan.FromSeconds(3), MessageStates.OutFailed, "SMTP connection failed");

        DeliveryReport report = timeline.ToReport("send-cut", "t", 1);

        Assert.True(timeline.IsComplete);
        Assert.Equal(DeliveryOutcome.Failed, report.Outcome);
        Assert.Equal("SMTP connection failed", report.Error);
        Assert.Equal(1, report.ExitCode);
    }

    [Fact]
    public void RepeatedObservationsDoNotCreateEvents()
    {
        var timeline = new DeliveryTimeline(expectsReceiver: false);
        timeline.ObserveState(TimeSpan.Zero, MessageStates.OutPending, null);
        timeline.ObserveState(TimeSpan.FromSeconds(1), MessageStates.OutPending, null);
        timeline.ObserveConnectivity(TimeSpan.Zero, 3000);
        timeline.ObserveConnectivity(TimeSpan.FromSeconds(1), 3500);

        Assert.Equal(2, timeline.Events.Count);
    }
}
