using EmergencyKit.DeltaChat;

namespace EmergencyKit.Lab.Measurement;

/// <summary>
/// Collects polled observations and turns them into a <see cref="DeliveryReport"/>.
/// Contains no I/O so the evaluation rules are unit-testable.
/// </summary>
public sealed class DeliveryTimeline(bool expectsReceiver)
{
    private readonly List<DeliveryEvent> _events = [];
    private int? _lastState;
    private int? _lastConnectivity;
    private string? _error;

    public TimeSpan? AcceptedAfter { get; private set; }
    public TimeSpan? ReceivedAfter { get; private set; }
    public bool HasFailed { get; private set; }

    /// <summary>True when no further polling can change the result.</summary>
    public bool IsComplete => HasFailed || (AcceptedAfter is not null && (!expectsReceiver || ReceivedAfter is not null));

    public IReadOnlyList<DeliveryEvent> Events => _events;

    public void ObserveState(TimeSpan elapsed, int state, string? error)
    {
        if (state == _lastState)
        {
            return;
        }

        _lastState = state;
        _events.Add(new DeliveryEvent(elapsed, "Sender", MessageStates.Describe(state)));

        if (MessageStates.IsAccepted(state))
        {
            AcceptedAfter ??= elapsed;
        }
        else if (state == MessageStates.OutFailed)
        {
            HasFailed = true;
            _error = string.IsNullOrWhiteSpace(error) ? "Delta Chat gives no reason." : error;
        }
    }

    public void ObserveConnectivity(TimeSpan elapsed, int connectivity)
    {
        // Only the coarse class matters; 3000..3999 etc. are the same state for the user.
        var bucket = connectivity / 1000;
        if (bucket == _lastConnectivity)
        {
            return;
        }

        _lastConnectivity = bucket;
        _events.Add(new DeliveryEvent(elapsed, "Connection", MessageStates.DescribeConnectivity(connectivity)));
    }

    public void ObserveArrival(TimeSpan elapsed)
    {
        if (ReceivedAfter is not null)
        {
            return;
        }

        ReceivedAfter = elapsed;
        _events.Add(new DeliveryEvent(elapsed, "Recipient", "message arrived"));
    }

    public DeliveryReport ToReport(string label, string token, int messageId)
    {
        DeliveryOutcome outcome = HasFailed ? DeliveryOutcome.Failed
            : IsComplete ? DeliveryOutcome.Delivered
            : DeliveryOutcome.TimedOut;
        return new DeliveryReport(label, token, messageId, outcome, AcceptedAfter, ReceivedAfter, _error, [.. _events]);
    }
}
