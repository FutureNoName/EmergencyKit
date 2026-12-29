using EmergencyKit.Analysis;
using EmergencyKit.Channels;

namespace EmergencyKit.Tests.Fakes;

internal sealed class GuidanceOnly(string id, Viability viability) : ICommunicationChannel, IGuidanceSource
{
    public string Id => id;

    public string DisplayName => id;

    public ChannelGuidance Guidance => new($"{id} used by hand", [], null);

    public Task<Assessment> AssessAsync(NetworkSnapshot snapshot, CancellationToken cancellationToken) =>
        Task.FromResult(new Assessment(id, id, viability, []));
}
