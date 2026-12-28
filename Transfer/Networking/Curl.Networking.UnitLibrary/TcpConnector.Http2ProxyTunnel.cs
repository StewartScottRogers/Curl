using System.Runtime.ExceptionServices;
using Curl.Http2;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

public sealed partial class TcpConnector
{
    /// <summary>The ALPN identifier of HTTP/2 over TLS, on which an HTTPS proxy is tunnelled through an HTTP/2 stream.</summary>
    private const string Http2ApplicationProtocol = "h2";

    /// <summary>
    /// The <c>%{http_connect}</c> an HTTP/2 tunnel records: none. curl 8.23.0's <c>cf-h2-proxy.c</c>
    /// never sets <c>data->info.httpproxycode</c> (STD-258), so it prints <c>000</c> after a
    /// <c>200</c> answer; a CONNECT refused or never answered records none either.
    /// </summary>
    private const int NoRecordedConnectCode = 0;

    /// <summary>
    /// Tunnels through an HTTPS proxy that agreed on <c>h2</c> with an HTTP/2 <c>CONNECT</c> stream
    /// (<see cref="Http2ProxyTunnelConnection" />, ADR-0408), with curl 8.24.0's <c>-v</c> lines
    /// (measured, BL-7073 and BL-7543 Notes): <c>Proxy auth using</c> when a scheme is picked; <c>Establishing
    /// HTTP/2 proxy tunnel to</c>; the answer's status and header fields, with a <c>407</c>'s <c>authentication problem,
    /// ignoring.</c> line after the challenge the sent value used; on a <c>2xx</c> <c>CONNECT tunnel established, response</c> then <c>CONNECT phase completed for
    /// HTTP/2 proxy</c>, the reverse of the HTTP/1.1 tunnel's order; a GOAWAY is a line of its own whenever it is
    /// read. Any other answer is exit 7 with curl's <c>Could not connect to server</c>; a proxy that closes its
    /// connection first is exit 7 with <c>proxy closed connection</c>, and one that resets or refuses the
    /// stream, or whose connection fails, is exit 56 (STD-523, ADR-1686).
    /// </summary>
    private async ValueTask<ConnectResult> OpenHttp2TunnelAsync(
        DialedSocket dialed,
        TunnelRequest tunnel,
        string? proxyAuthorization,
        CancellationToken cancellationToken)
    {
        var events = tunnel.Target.Events;
        ConnectTunnelVerboseLines.ReportBeforeConnect(events, ProxyAuthRequestOf(tunnel.Destination, tunnel.Proxy), proxyAuthorization, answersChallenge: false, "HTTP/2");
        new NetworkDiagnosticLog(tunnel.Target.DiagnosticLog).TunnelRequested(tunnel.Proxy, tunnel.Destination.Host, tunnel.Destination.Port);
        var headerFields = Http2ProxyTunnelConnection.ConnectHeaderFields(tunnel.Destination.Host, tunnel.Destination.Port, tunnel.Proxy, _proxyTunnelOptions, proxyAuthorization);
        (int StatusCode, Http2ProxyTunnelConnection? Tunnel) opened = default;
        string? unansweredMessage = null;
        ExceptionDispatchInfo? exception = null;
        try
        {
            opened = await Http2ProxyTunnelConnection.OpenAsync(
                dialed.Connection,
                headerFields,
                fields => ReportHttp2ConnectReply(fields, events, proxyAuthorization),
                events.ReportInfo,
                cancellationToken).ConfigureAwait(false);
        }
        catch (Http2ProxyConnectFailedException failure)
        {
            unansweredMessage = failure.Message;
        }
        catch (Exception caught)
        {
            exception = ExceptionDispatchInfo.Capture(caught);
        }

        var (statusCode, tunnelConnection) = opened;
        if (tunnelConnection is null)
        {
            // The proxy's connection goes whether the CONNECT was refused or could not be exchanged.
            await dialed.Connection.DisposeAsync().ConfigureAwait(false);
            exception?.Throw();
            return UnopenedHttp2Tunnel(unansweredMessage, statusCode, events)
                .WithTcpConnectedBeforeFailure(true)
                .WithEndPointsBeforeFailure(dialed.LocalEndPoint, dialed.RemoteEndPoint);
        }

        EndProxyAuthorization(proxyAuthorization);
        events.ReportInfo($"CONNECT tunnel established, response {statusCode}");
        events.ReportInfo("CONNECT phase completed for HTTP/2 proxy");
        tunnelConnection.ProxyClosedMessage = ProxyClosedMessageUnder(tunnel.Target.UseTls, OperatingSystem.IsWindows());
        var timings = new ConnectTimings(tunnel.Started, tunnel.NameResolved, timeProvider.GetTimestamp(), null);
        new NetworkDiagnosticLog(tunnel.Target.DiagnosticLog).TunnelEstablished(tunnel.Proxy, tunnel.Destination.Host, tunnel.Destination.Port, statusCode);
        var securing = SecureWhenAskedAsync(dialed with { Connection = tunnelConnection }, tunnel.Target, timings, NoRecordedConnectCode, cancellationToken);
        var secured = await CarryingConnectReplyAsync(securing, dialed, new ConnectReply(NoRecordedConnectCode, 0, 0)).ConfigureAwait(false);
        return secured.WithProxyAuthenticatedWithNegotiate(IsNegotiateValue(proxyAuthorization));
    }

    // curl's lines for the proxy's answer: the status, then the fields after :status, which comes first.
    private static void ReportHttp2ConnectReply(IReadOnlyList<HeaderField> fields, ITransferEvents events, string? proxyAuthorization)
    {
        events.ReportInfo($"CONNECT Response Status {fields[0].Value}");
        events.ReportInfo($"Response Headers ({fields.Count - 1} total):");
        var refusedScheme = fields[0].Value == "407"
            ? ConnectTunnelVerboseLines.RefusedScheme(proxyAuthorization, DigestStaleChallenge.IsOfferedIn([.. fields.Select(field => field.Value)]))
            : null;
        foreach (var field in fields.Skip(1))
        {
            var line = $"{field.Name}: {field.Value}";
            events.ReportInfo($"  {line}");
            if (refusedScheme is not null)
            {
                ConnectTunnelVerboseLines.ReportProblemLines(events, line, refusedScheme);
            }
        }
    }

    /// <summary>
    /// Gives curl's exit-56 message for a proxy that closes its connection cleanly under the target's TLS: off
    /// Windows the OpenSSL build reads it as a system-call failure (measured with curl 8.24.0 on Linux, BL-7073
    /// Notes); <see langword="null" />, the exit code's own text, on Windows and for a target without TLS.
    /// </summary>
    internal static string? ProxyClosedMessageUnder(bool targetUsesTls, bool isWindows) =>
        targetUsesTls && !isWindows ? "OpenSSL SSL_read: SSL_ERROR_SYSCALL, errno 0" : null;

    /// <summary>
    /// Gives the failure of a CONNECT that opened no tunnel: exit 56 with <paramref name="unansweredMessage" /> when the
    /// proxy failed the exchange, else exit 7, the proxy having closed its connection before any status (<c>0</c>) or
    /// answered another one. A message curl words itself, not the exit code's own text, is a <c>-v</c> line too
    /// (measured with curl 8.24.0, BL-6979 Notes).
    /// </summary>
    private static ConnectResult UnopenedHttp2Tunnel(string? unansweredMessage, int statusCode, ITransferEvents events)
    {
        if (unansweredMessage is null && statusCode != 0)
        {
            return ConnectResult.Failed(CurlExitCode.CouldntConnect, "Could not connect to server");
        }

        var message = unansweredMessage ?? "proxy closed connection";
        if (message != Http2ProxyTunnelConnection.ReceiveFailed)
        {
            events.ReportInfo(message);
        }

        return ConnectResult.Failed(unansweredMessage is null ? CurlExitCode.CouldntConnect : CurlExitCode.RecvError, message);
    }
}
