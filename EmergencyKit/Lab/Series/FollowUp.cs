namespace EmergencyKit.Lab.Series;

/// <summary>
/// What happened to the message after the run, once the rules were switched off again.
/// Times count from the moment the rules were lifted (recovery time) and are only set for steps that happened
/// after that moment; a step already done during the run stays null.
/// </summary>
/// <param name="AcceptedAfterRecovery">Recovery time until the server accepted the message.</param>
/// <param name="ArrivedAfterRecovery">Recovery time until the message arrived.</param>
/// <param name="ConfirmedAfterRecovery">Recovery time until the message was confirmed.</param>
/// <param name="Settled">Arrived and confirmed (or failed for good) before the drain deadline.</param>
/// <param name="Copies">Copies at the receiver; more than one is a duplicate.</param>
public sealed record FollowUp(
    TimeSpan? AcceptedAfterRecovery, TimeSpan? ArrivedAfterRecovery, TimeSpan? ConfirmedAfterRecovery, int Copies, bool Settled);
