namespace EmergencyKit.Lab.Measurement;

/// <summary>One observed change, relative to the moment the message was handed to Delta Chat.</summary>
public sealed record DeliveryEvent(TimeSpan Elapsed, string Source, string Value);
