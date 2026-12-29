using EmergencyKit.Analysis;

namespace EmergencyKit.Tests.Fakes;

internal sealed class FixedCheck(params Fact[] facts) : INetworkCheck
{
    public Task<IReadOnlyList<Fact>> RunAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Fact>>(facts);
}
