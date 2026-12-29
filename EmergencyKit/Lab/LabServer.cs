namespace EmergencyKit.Lab;

/// <summary>
/// Connection data of the lab mail servers (MailNetworkLab/mailserver). Implicit TLS on 993/465 with a
/// self-signed certificate, which is why invalid certificates are accepted. Only for loopback lab servers.
/// </summary>
public sealed record LabServer(string Host, string Password, int ImapPort = 993, int SmtpPort = 465)
{
    /// <summary>JSON-RPC EnteredLoginParam for add_or_update_transport.</summary>
    public object LoginFor(string address) => new Dictionary<string, object?>
    {
        ["addr"] = address,
        ["password"] = Password,
        ["imapServer"] = Host,
        ["imapPort"] = ImapPort,
        ["imapFolder"] = null,
        ["imapSecurity"] = "ssl",
        ["imapUser"] = null,
        ["smtpServer"] = Host,
        ["smtpPort"] = SmtpPort,
        ["smtpSecurity"] = "ssl",
        ["smtpUser"] = null,
        ["smtpPassword"] = null,
        ["certificateChecks"] = "acceptInvalidCertificates",
    };
}
