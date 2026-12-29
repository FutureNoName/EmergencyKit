namespace EmergencyKit.Lab;

/// <summary>Switches MailNetworkLab rules. A seam so the series runner is testable without the lab.</summary>
public interface ILabControl
{
    Task SetAsync(string ruleId, bool enabled, CancellationToken cancellationToken);
}
