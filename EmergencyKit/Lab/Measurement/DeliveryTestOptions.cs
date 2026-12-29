namespace EmergencyKit.Lab.Measurement;

/// <summary>Input for one lab delivery test.</summary>
/// <param name="SenderAccount">Account whose traffic goes through the lab proxy.</param>
/// <param name="Contact">Contact display name, name, e-mail address or numeric contact id in the sender account.</param>
/// <param name="ReceiverAccount">Optional second account in the same accounts directory; used to detect arrival.</param>
/// <param name="ProxyUrl">Proxy for the sender, e.g. socks5://127.0.0.1:25300. Null leaves the sender's proxy settings unchanged.</param>
/// <param name="Label">Name of the measurement in the results.</param>
/// <param name="Timeout">Maximum waiting time for the end state.</param>
/// <param name="ConnectWait">Maximum waiting time for a connection before sending.</param>
/// <param name="PollInterval">Time between two state checks.</param>
/// <param name="KeepProxy">Keep the proxy configured after the test instead of restoring the previous settings.</param>
/// <param name="ReceiverProxyUrl">Optional proxy for the receiver account, e.g. MailNetworkLab's B → A entrance.</param>
public sealed record DeliveryTestOptions(
    int SenderAccount,
    string Contact,
    int? ReceiverAccount,
    Uri? ProxyUrl,
    string Label,
    TimeSpan Timeout,
    TimeSpan ConnectWait,
    TimeSpan PollInterval,
    bool KeepProxy,
    Uri? ReceiverProxyUrl = null)
{
    /// <summary>Returns a list of problems; empty when the options are usable.</summary>
    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (SenderAccount <= 0)
        {
            errors.Add("--sender must be an account ID > 0.");
        }

        if (ReceiverAccount is { } receiver && (receiver <= 0 || receiver == SenderAccount))
        {
            errors.Add("--receiver must be an account ID > 0 other than --sender.");
        }

        if (string.IsNullOrWhiteSpace(Contact))
        {
            errors.Add("--to must not be empty.");
        }

        if (ProxyUrl is { } proxy)
        {
            if (proxy.Scheme is not ("socks5" or "http" or "https"))
            {
                errors.Add("--proxy must use socks5://, http:// or https://.");
            }

            if (!proxy.IsLoopback)
            {
                errors.Add("--proxy must point to localhost; the lab is for local use only.");
            }
        }
        if (ReceiverProxyUrl is { } receiverProxy)
        {
            if (ReceiverAccount is null)
            {
                errors.Add("--receiver-proxy needs --receiver.");
            }

            if (receiverProxy.Scheme is not ("socks5" or "http" or "https") || !receiverProxy.IsLoopback)
            {
                errors.Add("--receiver-proxy must be a local socks5://, http:// or https:// proxy.");
            }
        }

        if (Timeout <= TimeSpan.Zero)
        {
            errors.Add("--timeout must be greater than 0.");
        }

        if (ConnectWait < TimeSpan.Zero)
        {
            errors.Add("--connect-wait must not be negative.");
        }

        if (PollInterval < TimeSpan.FromMilliseconds(50))
        {
            errors.Add("--poll-ms must be at least 50.");
        }

        return errors;
    }
}
