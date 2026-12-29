using EmergencyKit.Delivery;

namespace EmergencyKit.Lab.Series;

/// <summary>Everything the runner needs from Delta Chat; faked in tests.</summary>
public interface ISeriesTarget
{
    /// <summary>Sets the sender's proxy (null = none) and reconnects.</summary>
    Task UseProxyAsync(string? proxy, CancellationToken cancellationToken);

    /// <summary>
    /// Brings the sender to a fresh connection state before a run, so a back-off left by the previous run
    /// does not delay this one (runs stay independent). Returns false if no connection came up in time.
    /// </summary>
    Task<bool> PrepareAsync(CancellationToken cancellationToken);

    /// <summary>Restores the proxy settings the sender had before the series.</summary>
    Task RestoreAsync(CancellationToken cancellationToken);

    Task<KitReport> SendAsync(string text, DeliveryPolicy policy, CancellationToken cancellationToken);

    /// <summary>Follows the report's message until it settles or <paramref name="timeout"/> passes.</summary>
    Task<FollowUp?> FollowAsync(KitReport report, TimeSpan timeout, TimeSpan poll, CancellationToken cancellationToken);
}
