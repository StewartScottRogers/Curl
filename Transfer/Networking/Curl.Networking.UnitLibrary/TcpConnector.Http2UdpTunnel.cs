using System.Runtime.ExceptionServices;
using Curl.Http2;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

public sealed partial class TcpConnector
{
    /// <summary>
    /// Opens a CONNECT-UDP tunnel on an HTTPS proxy that agreed <c>h2</c> under <c>--proxy-http2</c>: an extended
    /// CONNECT with <c>:protocol connect-udp</c> (RFC 9298), with curl 8.24.0's <c>-v</c> lines (measured, BL-7049).
    /// Any <c>2xx</c> opens it, with or without <c>capsule-protocol</c>; any other status is exit 7
    /// <c>Failed to establish CONNECT-UDP tunnel, response &lt;n&gt;</c>, and an exchange that fails is exit 56. A
    /// <c>407</c> is not answered, and nothing goes to the header output. The proxy's connection is disposed unless the
    /// tunnel opens, a cancelled or timed-out CONNECT included (BL-7555).
    /// </summary>
    private async ValueTask<(IConnection? Tunnel, MultiplexedConnectResult? Failure)> OpenHttp2UdpTunnelAsync(
        IConnection connection,
        TunnelRequest tunnel,
        string? proxyAuthorization,
        CancellationToken cancellationToken)
    {
        (IConnection? Tunnel, MultiplexedConnectResult? Failure) result = default;
        ExceptionDispatchInfo? exception = null;
        try
        {
            result = await ExchangeHttp2ConnectUdpAsync(connection, tunnel, proxyAuthorization, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception caught)
        {
            MarkIfCanceledAwaitingConnectReply(caught);
            exception = ExceptionDispatchInfo.Capture(caught);
        }

        if (result.Tunnel is null)
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            exception?.Throw();
        }

        return result;
    }

    private static async ValueTask<(IConnection? Tunnel, MultiplexedConnectResult? Failure)> ExchangeHttp2ConnectUdpAsync(
        IConnection connection,
        TunnelRequest tunnel,
        string? proxyAuthorization,
        CancellationToken cancellationToken)
    {
        var events = tunnel.Target.Events;
        var (proxy, destination) = (tunnel.Proxy, tunnel.Destination);
        events.ReportInfo($"Establishing HTTP/2 proxy UDP tunnel to {HttpProxyTunnel.FormatAuthority(destination.Host, destination.Port)}");
        var headerFields = Http2ProxyTunnelConnection.ConnectUdpHeaderFields(destination.Host, destination.Port, proxy, proxyAuthorization);
        IReadOnlyList<HeaderField> replyFields = [];
        (int StatusCode, Http2ProxyTunnelConnection? Tunnel) opened;
        try
        {
            opened = await Http2ProxyTunnelConnection.OpenAsync(connection, headerFields, fields => replyFields = fields, reportGoAway: null, cancellationToken).ConfigureAwait(false);
        }
        catch (Http2ProxyConnectFailedException failure)
        {
            events.ReportInfo(failure.Message);
            return (null, MultiplexedConnectResult.Failed(CurlExitCode.RecvError, failure.Message));
        }

        ReportConnectUdpReply(events, opened.StatusCode, replyFields);
        if (opened.Tunnel is null)
        {
            var message = $"Failed to establish CONNECT-UDP tunnel, response {opened.StatusCode}";
            events.ReportInfo(message);
            return (null, MultiplexedConnectResult.Failed(CurlExitCode.CouldntConnect, message));
        }

        var missing = replyFields.Any(field => field.Name == "capsule-protocol") ? string.Empty : " but no capsule-protocol header found";
        events.ReportInfo($"CONNECT-UDP tunnel established, response {opened.StatusCode}{missing}");
        events.ReportInfo("CONNECT-UDP phase completed for HTTP/2 proxy");
        return (opened.Tunnel, null);
    }

    // The reply's status, then its header fields other than :status, as curl lists them.
    private static void ReportConnectUdpReply(ITransferEvents events, int statusCode, IReadOnlyList<HeaderField> replyFields)
    {
        HeaderField[] fields = [.. replyFields.Where(field => field.Name != ":status")];
        events.ReportInfo($"CONNECT-UDP Response Status {statusCode}");
        events.ReportInfo($"Response Headers ({fields.Length} total):");
        foreach (var field in fields)
        {
            events.ReportInfo($"  {field.Name}: {field.Value}");
        }
    }
}
