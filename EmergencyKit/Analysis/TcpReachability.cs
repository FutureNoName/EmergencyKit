using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace EmergencyKit.Analysis;

public sealed class TcpReachability(TimeSpan timeout) : ITcpReachability
{
    public async Task<TcpResult> ConnectAsync(DnsEndPoint endpoint, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        var start = Stopwatch.GetTimestamp();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            using var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
            await socket.ConnectAsync(endpoint.Host, endpoint.Port, deadline.Token).ConfigureAwait(false);
            return new TcpResult(true, Stopwatch.GetElapsedTime(start), null);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new TcpResult(false, Stopwatch.GetElapsedTime(start), "timeout");
        }
        catch (SocketException ex)
        {
            return new TcpResult(false, Stopwatch.GetElapsedTime(start), ex.SocketErrorCode.ToString());
        }
    }

    /// <summary>Parses <c>host:port</c> or <c>[v6]:port</c>.</summary>
    public static DnsEndPoint Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var colon = text.LastIndexOf(':');
        if (colon <= 0 || !int.TryParse(text.AsSpan(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var port) || port is < 1 or > 65535)
        {
            throw new FormatException($"\"{text}\" is not an endpoint of the form host:port.");
        }

        return new DnsEndPoint(text[..colon].Trim('[', ']'), port);
    }
}
