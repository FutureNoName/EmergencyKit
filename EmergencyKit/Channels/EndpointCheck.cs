using EmailPinger.Core.Analysis;

namespace EmergencyKit.Channels;

/// <summary>
/// Repeated check of one server a channel needs. <paramref name="Failure"/> is the most frequent failure step in
/// OONI's categories (<see cref="FailureClassification.ToOoni"/>), <see cref="FailureClass.None"/> if every sample worked.
/// </summary>
/// <param name="Target">Protocol, host and port of the checked server, or the proxy.</param>
/// <param name="Route">"direct" or the proxy the check went through.</param>
/// <param name="Samples">Number of samples taken.</param>
/// <param name="Successes">Number of samples that worked.</param>
/// <param name="Failure">Most frequent failure step.</param>
/// <param name="MedianMs">Median connect time of the successful samples.</param>
public sealed record EndpointCheck(string Target, string Route, int Samples, int Successes, FailureClass Failure, double? MedianMs)
{
    public string Ooni => Failure.ToOoni();

    /// <summary>Some samples worked, some did not: a flaky path, not a block.</summary>
    public bool Unstable => Successes > 0 && Successes < Samples;
}
