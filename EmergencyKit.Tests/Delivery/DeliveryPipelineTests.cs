using EmergencyKit.Analysis;
using EmergencyKit.Channels;
using EmergencyKit.Delivery;
using EmergencyKit.Tests.Fakes;
using static EmergencyKit.Channels.ChannelDeliveryStatus;

namespace EmergencyKit.Tests.Delivery;

public class DeliveryPipelineTests
{
    private static readonly DeliveryPolicy s_policy = new(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(10), TimeSpan.Zero);
    private static readonly OutgoingMessage s_message = new(Guid.NewGuid(), "Bob", "Hello");

    private readonly ManualTime _time = new();

    private DeliveryPipeline Pipeline(params ICommunicationChannel[] channels) =>
        new(new NetworkAnalyzer([new FixedCheck(new Fact(Facts.Internet, FactState.Yes, "test"))], _time), channels, _time);

    private Task<KitReport> SendAsync(params ICommunicationChannel[] channels) =>
        Pipeline(channels).SendAsync(s_message, s_policy, _ => { }, CancellationToken.None);

    [Fact]
    public async Task ConfirmedOnFirstChannelStopsAndSuggestsNothing()
    {
        var first = new ScriptedChannel("a", Viability.Likely, _time, Pending, Accepted, Confirmed);
        var second = new ScriptedChannel("b", Viability.Likely, _time, Confirmed);

        KitReport report = await SendAsync(first, second, new GuidanceOnly("matrix", Viability.Likely));

        Assert.Equal(KitOutcome.Confirmed, report.Outcome);
        Assert.Equal(0, report.ExitCode);
        Assert.Equal(0, second.Sent);
        AttemptRecord attempt = Assert.Single(report.Attempts);
        Assert.Equal(TimeSpan.FromSeconds(2), attempt.AcceptedAfter);
        Assert.Equal(TimeSpan.FromSeconds(3), attempt.ConfirmedAfter);
        Assert.Empty(report.Suggestions);
    }

    [Fact]
    public async Task TriesBetterRatedChannelFirstAndSkipsUnlikely()
    {
        var possible = new ScriptedChannel("possible", Viability.Possible, _time, Confirmed);
        var unlikely = new ScriptedChannel("unlikely", Viability.Unlikely, _time, Confirmed);
        var likely = new ScriptedChannel("likely", Viability.Likely, _time, Failed);

        KitReport report = await SendAsync(possible, unlikely, likely);

        Assert.Equal(["likely", "possible"], report.Attempts.Select(a => a.ChannelId));
        Assert.Equal(0, unlikely.Sent);
        Assert.Equal(KitOutcome.Confirmed, report.Outcome);
    }

    [Fact]
    public async Task FailedChannelFallsBackToNextOne()
    {
        KitReport report = await SendAsync(
            new ScriptedChannel("a", Viability.Likely, _time, Pending, Failed),
            new ScriptedChannel("b", Viability.Likely, _time, Confirmed));

        Assert.Equal(AttemptResult.Failed, report.Attempts[0].Result);
        Assert.Equal("broken", report.Attempts[0].Error);
        Assert.False(report.Attempts[0].MayStillBeSent);
        Assert.Equal(KitOutcome.Confirmed, report.Outcome);
    }

    [Fact]
    public async Task AcceptTimeoutFallsBackAndMarksPossibleDuplicate()
    {
        KitReport report = await SendAsync(
            new ScriptedChannel("a", Viability.Likely, _time, Pending),
            new ScriptedChannel("b", Viability.Likely, _time, Confirmed));

        AttemptRecord timeout = report.Attempts[0];
        Assert.Equal(AttemptResult.AcceptTimeout, timeout.Result);
        Assert.True(timeout.MayStillBeSent);
        Assert.Equal(KitOutcome.Confirmed, report.Outcome);
    }

    [Fact]
    public async Task SendExceptionFallsBackToNextOne()
    {
        KitReport report = await SendAsync(
            new ScriptedChannel("a", Viability.Likely, _time) { SendFailure = new InvalidOperationException("no contact") },
            new ScriptedChannel("b", Viability.Likely, _time, Confirmed));

        Assert.Equal(AttemptResult.SendError, report.Attempts[0].Result);
        Assert.Equal("no contact", report.Attempts[0].Error);
        Assert.Equal(KitOutcome.Confirmed, report.Outcome);
    }

    [Fact]
    public async Task AcceptedWithoutConfirmationIsPartialSuccessAndStops()
    {
        var second = new ScriptedChannel("b", Viability.Likely, _time, Confirmed);

        KitReport report = await SendAsync(new ScriptedChannel("a", Viability.Likely, _time, Accepted), second);

        Assert.Equal(KitOutcome.AcceptedUnconfirmed, report.Outcome);
        Assert.Equal(1, report.ExitCode);
        Assert.Equal(0, second.Sent);
        Assert.Equal(TimeSpan.FromSeconds(1), report.Attempts[0].AcceptedAfter);
    }

    [Fact]
    public async Task NothingAcceptedSuggestsUnusedChannelsBestFirstWithoutUnlikely()
    {
        KitReport report = await SendAsync(
            new ScriptedChannel("deltachat", Viability.Likely, _time, Failed),
            new GuidanceOnly("meshtastic", Viability.Possible),
            new GuidanceOnly("dead", Viability.Unlikely),
            new GuidanceOnly("matrix", Viability.Likely));

        Assert.Equal(KitOutcome.NotDelivered, report.Outcome);
        Assert.Equal(2, report.ExitCode);
        Assert.Equal(["matrix", "meshtastic"], report.Suggestions.Select(s => s.Assessment.ChannelId));
        Assert.Equal("matrix used by hand", report.Suggestions[0].Guidance?.Summary);
    }

    [Fact]
    public async Task UntriedMessagingChannelIsSuggestedWithoutGuidance()
    {
        KitReport report = await SendAsync(
            new ScriptedChannel("a", Viability.Likely, _time, Accepted),
            new ScriptedChannel("b", Viability.Possible, _time, Confirmed));

        Suggestion suggestion = Assert.Single(report.Suggestions);
        Assert.Equal("b", suggestion.Assessment.ChannelId);
        Assert.Null(suggestion.Guidance);
    }

    [Fact]
    public async Task FailingAssessmentCountsAsUnlikelyAndDoesNotHideOthers()
    {
        var broken = new ScriptedChannel("broken", Viability.Likely, _time, Confirmed) { AssessFailure = new IOException("rpc gone") };

        var (_, assessments) = await Pipeline(broken, new GuidanceOnly("matrix", Viability.Likely))
            .AssessAsync(_ => { }, CancellationToken.None);

        Assert.Equal(Viability.Unlikely, assessments[0].Viability);
        Assert.Contains("rpc gone", assessments[0].Evidence[0]);
        Assert.Equal(Viability.Likely, assessments[1].Viability);
    }
}
