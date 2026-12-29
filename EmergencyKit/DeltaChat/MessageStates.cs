namespace EmergencyKit.DeltaChat;

/// <summary>Delta Chat message states (DC_STATE_*) that matter for an outgoing message.</summary>
public static class MessageStates
{
    public const int OutPreparing = 18;
    public const int OutDraft = 19;
    public const int OutPending = 20;
    public const int OutFailed = 24;
    public const int OutDelivered = 26;
    public const int OutMdnReceived = 28;

    public static bool IsAccepted(int state) => state is OutDelivered or OutMdnReceived;

    public static string Describe(int state) => state switch
    {
        OutPreparing => "preparing (18)",
        OutDraft => "draft (19)",
        OutPending => "waiting to be sent (20)",
        OutFailed => "failed (24)",
        OutDelivered => "accepted by the server (26)",
        OutMdnReceived => "read (28)",
        _ => $"state {state}",
    };

    /// <summary>DC_CONNECTIVITY_* values are ranges: 1000 not connected, 2000 connecting, 3000 working, 4000 connected.</summary>
    public static string DescribeConnectivity(int value) => value switch
    {
        >= 4000 => $"connected ({value})",
        >= 3000 => $"working ({value})",
        >= 2000 => $"connecting ({value})",
        _ => $"not connected ({value})",
    };
}
