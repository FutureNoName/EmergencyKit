namespace EmergencyKit.Analysis;

/// <summary>A general measurement that runs once before the channels are rated. Add checks to measure more facts.</summary>
public interface INetworkCheck
{
    Task<IReadOnlyList<Fact>> RunAsync(CancellationToken cancellationToken);
}
