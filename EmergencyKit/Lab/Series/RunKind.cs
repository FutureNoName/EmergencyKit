namespace EmergencyKit.Lab.Series;

public enum RunKind
{
    /// <summary>Same path (proxy) as the measurement, but no lab rule active.</summary>
    Control,
    /// <summary>Rules of the scenario active.</summary>
    Measured,
}
