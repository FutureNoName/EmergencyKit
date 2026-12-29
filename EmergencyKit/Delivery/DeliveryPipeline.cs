using EmergencyKit.Analysis;
using EmergencyKit.Channels;

namespace EmergencyKit.Delivery;

/// <summary>
/// Analyze → rate every channel → try messaging channels that are at least <see cref="Viability.Possible"/>,
/// best first → verify → next channel on failure → list the remaining options.
/// Acceptance without confirmation is a partial success and stops the pipeline, because a second channel
/// would very likely produce a duplicate.
/// </summary>
/// <remarks>Channels are tried one after another, so attempts never overlap and times are not distorted by each other.</remarks>
public sealed class DeliveryPipeline(NetworkAnalyzer analyzer, IReadOnlyList<ICommunicationChannel> channels, TimeProvider time)
{
    public async Task<(NetworkSnapshot Snapshot, IReadOnlyList<Assessment> Assessments)> AssessAsync(
        Action<string> log, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(log);
        NetworkSnapshot snapshot = await analyzer.RunAsync(cancellationToken).ConfigureAwait(false);
        log("Network measured.");
        var assessments = new List<Assessment>();
        foreach (ICommunicationChannel channel in channels)
        {
            assessments.Add(await AssessAsync(channel, snapshot, cancellationToken).ConfigureAwait(false));
            log($"{channel.DisplayName}: {assessments[^1].Viability}");
        }

        return (snapshot, assessments);
    }

    public async Task<KitReport> SendAsync(OutgoingMessage message, DeliveryPolicy policy, Action<string> log, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(log);
        var (snapshot, assessments) = await AssessAsync(log, cancellationToken).ConfigureAwait(false);
        var attempts = new List<AttemptRecord>();
        KitOutcome outcome = KitOutcome.NotDelivered;

        IOrderedEnumerable<(ICommunicationChannel channel, Assessment assessment, int index)> candidates = channels
            .Select((channel, index) => (channel, assessment: assessments[index], index))
            .Where(c => c.channel is IMessagingChannel && c.assessment.Viability >= Viability.Possible)
            .OrderByDescending(c => c.assessment.Viability).ThenBy(c => c.index);

        foreach (var (channel, _, _) in candidates)
        {
            log($"Trying {channel.DisplayName} …");
            AttemptRecord record = await TryAsync((IMessagingChannel)channel, message, policy, cancellationToken).ConfigureAwait(false);
            attempts.Add(record);
            log($"{channel.DisplayName}: {record.Result}{(record.Error is null ? "" : $" ({record.Error})")}");
            if (record.Result == AttemptResult.Confirmed)
            {
                outcome = KitOutcome.Confirmed;
                break;
            }

            if (record.Result == AttemptResult.AcceptedUnconfirmed)
            {
                outcome = KitOutcome.AcceptedUnconfirmed;
                break;
            }
        }

        var used = attempts.Select(a => a.ChannelId).ToHashSet(StringComparer.Ordinal);
        List<Suggestion> suggestions = outcome == KitOutcome.Confirmed ? [] : channels
            .Select((channel, index) => (channel, assessment: assessments[index], index))
            .Where(c => !used.Contains(c.channel.Id) && c.assessment.Viability >= Viability.Possible)
            .OrderByDescending(c => c.assessment.Viability).ThenBy(c => c.index)
            .Select(c => new Suggestion(c.assessment, (c.channel as IGuidanceSource)?.Guidance))
            .ToList();

        return new KitReport(message.Id, snapshot, assessments, attempts, outcome, suggestions);
    }

    private async Task<AttemptRecord> TryAsync(IMessagingChannel channel, OutgoingMessage message, DeliveryPolicy policy, CancellationToken cancellationToken)
    {
        SendAttempt attempt;
        var start = time.GetTimestamp();
        try
        {
            attempt = await channel.SendAsync(message, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return new AttemptRecord(channel.Id, AttemptResult.SendError, null, null, ex.Message, MayStillBeSent: false);
        }

        TimeSpan? acceptedAfter = null;
        TimeSpan? arrivedAfter = null;
        while (true)
        {
            ChannelDeliveryState state = await channel.GetStateAsync(attempt, cancellationToken).ConfigureAwait(false);
            // Deadlines use the current time; reported times prefer the channel's event timestamps.
            TimeSpan elapsed = time.GetElapsedTime(start);
            TimeSpan At(long? timestamp) => timestamp is { } t ? time.GetElapsedTime(start, t) : elapsed;
            if (state.ArrivedAt is { } arrived)
            {
                arrivedAfter ??= time.GetElapsedTime(start, arrived);
            }

            AttemptRecord Record(AttemptResult result, TimeSpan? accepted, TimeSpan? confirmed, string? error, bool mayStillBeSent) =>
                new(channel.Id, result, accepted, confirmed, error, mayStillBeSent) { ArrivedAfter = arrivedAfter, Reference = attempt.Reference };

            switch (state.Status)
            {
                case ChannelDeliveryStatus.Failed:
                    return Record(AttemptResult.Failed, acceptedAfter, null, state.Error, mayStillBeSent: false);
                case ChannelDeliveryStatus.Confirmed:
                    return Record(AttemptResult.Confirmed, acceptedAfter ?? At(state.AcceptedAt), At(state.ConfirmedAt), null, mayStillBeSent: false);
                case ChannelDeliveryStatus.Accepted:
                    acceptedAfter ??= At(state.AcceptedAt);
                    break;
            }

            if (acceptedAfter is null && elapsed >= policy.AcceptTimeout)
            {
                return Record(AttemptResult.AcceptTimeout, null, null,
                    "No server accepted the message within the deadline.", mayStillBeSent: true);
            }

            if (acceptedAfter is { } accepted && elapsed - accepted >= policy.ConfirmTimeout)
            {
                return Record(AttemptResult.AcceptedUnconfirmed, accepted, null,
                    "Accepted by the server, but no confirmation from the recipient within the deadline.", mayStillBeSent: false);
            }

            await Task.Delay(policy.PollInterval, time, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>An exception while rating one channel must not hide the others.</summary>
    private static async Task<Assessment> AssessAsync(ICommunicationChannel channel, NetworkSnapshot snapshot, CancellationToken cancellationToken)
    {
        try
        {
            return await channel.AssessAsync(snapshot, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return new Assessment(channel.Id, channel.DisplayName, Viability.Unlikely, [$"Rating failed: {ex.Message}"]);
        }
    }
}
