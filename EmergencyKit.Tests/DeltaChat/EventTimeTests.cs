using System.Text.Json;
using EmergencyKit.Analysis;
using EmergencyKit.Channels;
using EmergencyKit.Delivery;
using EmergencyKit.DeltaChat;
using EmergencyKit.Lab;
using EmergencyKit.Tests.Fakes;
using static EmergencyKit.Channels.ChannelDeliveryStatus;

namespace EmergencyKit.Tests.DeltaChat;

public class EventTimeTests
{
    private static long Seconds(double s) => TimeSpan.FromSeconds(s).Ticks;

    [Fact]
    public async Task PipelinePrefersEventTimesOverPollTimes()
    {
        var time = new ManualTime();
        var channel = new ScriptedChannel("a", Viability.Likely, time, Pending, Accepted, Confirmed)
        {
            Times = [(null, null, null), (Seconds(1.5), null, null), (Seconds(1.5), Seconds(2.5), Seconds(2.2))],
        };
        var pipeline = new DeliveryPipeline(new NetworkAnalyzer([], time), [channel], time);

        KitReport report = await pipeline.SendAsync(new OutgoingMessage(Guid.NewGuid(), "b", "t"),
            new DeliveryPolicy(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(10), TimeSpan.Zero), _ => { }, CancellationToken.None);

        AttemptRecord attempt = Assert.Single(report.Attempts);
        Assert.Equal(TimeSpan.FromSeconds(1.5), attempt.AcceptedAfter);
        Assert.Equal(TimeSpan.FromSeconds(2.5), attempt.ConfirmedAfter);
        Assert.Equal(TimeSpan.FromSeconds(2.2), attempt.ArrivedAfter);
        Assert.Equal("1", attempt.Reference);
    }

    [Fact]
    public async Task EventLogKeepsTheFirstTimeOfKnownMessageEvents()
    {
        var time = new ManualTime();
        var rpc = new EventRpc(time,
            new { contextId = 1, @event = new { kind = "MsgDelivered", chatId = 10, msgId = 42 } },
            new { contextId = 1, @event = new { kind = "MsgDelivered", chatId = 10, msgId = 42 } },
            new { contextId = 2, @event = new { kind = "IncomingMsg", chatId = 11, msgId = 7 } },
            new { contextId = 1, @event = new { kind = "ConnectivityChanged" } });
        var log = new DeltaChatEventLog(rpc, time);

        log.Start();
        await rpc.Drained.WaitAsync(TimeSpan.FromSeconds(5));
        await log.DisposeAsync();

        Assert.Equal(TimeSpan.FromSeconds(1).Ticks, log.FirstSeen(1, 42, MessageEventKind.Delivered));
        Assert.Equal(TimeSpan.FromSeconds(3).Ticks, log.FirstSeen(2, 7, MessageEventKind.Incoming));
        Assert.Null(log.FirstSeen(1, 42, MessageEventKind.Read));
        Assert.Null(log.Fault);
    }

    [Fact]
    public async Task LabChannelTakesArrivalFromTheReceiversIncomingEvent()
    {
        var time = new ManualTime();
        var inner = new ScriptedChannel("deltachat", Viability.Likely, time, Accepted);
        var rpc = new ScriptedRpc(new() { ["search_messages"] = () => new[] { 7 } });
        var lab = new LabReadReceiptChannel(inner, rpc, receiverAccount: 2, time, new FixedEvents { [(2, 7, MessageEventKind.Incoming)] = 99 });

        SendAttempt attempt = await lab.SendAsync(new OutgoingMessage(Guid.NewGuid(), "b", "t"), CancellationToken.None);
        ChannelDeliveryState state = await lab.GetStateAsync(attempt, CancellationToken.None);

        Assert.Equal(99, state.ArrivedAt);
        Assert.Contains("markseen_msgs", rpc.Calls);
        Assert.Equal(1, await lab.CountCopiesAsync(attempt, CancellationToken.None));
    }

    /// <summary>Hands out queued events one per call (one second apart), then waits until cancelled like the real long poll.</summary>
    private sealed class EventRpc(ManualTime time, params object[] events) : IDeltaChatRpc
    {
        private readonly Queue<object> _events = new(events);
        private readonly TaskCompletionSource _drained = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Drained => _drained.Task;

        public async Task<JsonDocument> CallAsync(string method, object? arguments = null, CancellationToken cancellationToken = default)
        {
            Assert.Equal("get_next_event", method);
            if (_events.Count == 0)
            {
                _drained.TrySetResult();
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            time.Advance(TimeSpan.FromSeconds(1));
            return JsonDocument.Parse(JsonSerializer.Serialize(new { jsonrpc = "2.0", id = 1, result = _events.Dequeue() }));
        }
    }
}
