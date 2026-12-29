namespace EmergencyKit.Analysis;

/// <summary>Runs all checks and merges their facts. A failing check yields no facts instead of stopping the kit.</summary>
public sealed class NetworkAnalyzer(IEnumerable<INetworkCheck> checks, TimeProvider time)
{
    public async Task<NetworkSnapshot> RunAsync(CancellationToken cancellationToken)
    {
        var facts = new List<Fact>();
        foreach (INetworkCheck check in checks)
        {
            try
            {
                facts.AddRange(await check.RunAsync(cancellationToken).ConfigureAwait(false));
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                facts.Add(new Fact("check-error", FactState.Unknown, $"{check.GetType().Name}: {ex.Message}"));
            }
        }

        return NetworkSnapshot.From(time.GetUtcNow(), facts);
    }
}
