using System.Text.Json;
using System.Text.Json.Serialization;

namespace EmergencyKit.Lab.Series;

/// <summary>
/// Measurement series for <c>lab-series</c>. Times are seconds. With <see cref="Control"/> every measured run is
/// preceded by a control run on the same path without rules, like OONI's control measurement.
/// </summary>
public sealed record SeriesPlan(
    int Repetitions,
    IReadOnlyList<SeriesScenario> Scenarios,
    double AcceptTimeout = 60,
    double ConfirmTimeout = 30,
    double DrainTimeout = 180,
    double Pause = 2,
    int PollMs = 250,
    bool Control = true)
{
    private static readonly JsonSerializerOptions s_json = new(JsonSerializerDefaults.Web)
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static async Task<SeriesPlan> LoadAsync(string path, CancellationToken cancellationToken)
    {
        await using FileStream stream = File.OpenRead(path);
        SeriesPlan plan = await JsonSerializer.DeserializeAsync<SeriesPlan>(stream, s_json, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidDataException($"{path}: empty measurement plan.");
        plan.Validate(path);
        return plan;
    }

    public void Validate(string source)
    {
        if (Repetitions < 1)
        {
            throw new InvalidDataException($"{source}: repetitions must be ≥ 1.");
        }

        if (Scenarios is null || Scenarios.Count == 0)
        {
            throw new InvalidDataException($"{source}: at least one scenario is required.");
        }

        if (AcceptTimeout <= 0 || ConfirmTimeout < 0 || DrainTimeout < 0 || Pause < 0 || PollMs < 50)
        {
            throw new InvalidDataException($"{source}: acceptTimeout > 0, confirmTimeout/drainTimeout/pause ≥ 0, pollMs ≥ 50.");
        }

        IGrouping<string, SeriesScenario>? duplicate = Scenarios.GroupBy(s => s.Label, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidDataException($"{source}: duplicate scenario \"{duplicate.Key}\".");
        }

        foreach (SeriesScenario scenario in Scenarios)
        {
            if (string.IsNullOrWhiteSpace(scenario.Label) || scenario.Rules is null)
            {
                throw new InvalidDataException($"{source}: every scenario needs label and rules (may be empty).");
            }

            if (scenario.Proxy is { } proxy && !Uri.TryCreate(proxy, UriKind.Absolute, out _))
            {
                throw new InvalidDataException($"{source}: proxy \"{proxy}\" is not a URL.");
            }
        }
    }
}
