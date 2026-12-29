namespace EmergencyKit.Lab;

/// <summary>The two connected accounts and how long the SecureJoin took.</summary>
public sealed record LabSetupResult(LabAccount Sender, LabAccount Receiver, TimeSpan JoinedAfter);
