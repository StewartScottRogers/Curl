using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// A CONNECT or CONNECT-UDP reply whose head a time limit cut short: the lines that had ended are shown, written and
/// counted before the cancellation goes on, as curl 8.24.0 does (measured on Windows and Linux, BL-7587, ADR-2037).
/// </summary>
public sealed partial class TcpConnector
{
    private static async ValueTask<HttpProxyTunnelReply> ReadReplyKeepingCutShortHeadAsync(
        IConnection connection,
        TunnelRequest tunnel,
        IConnectReplyHeadWritingEvents? headOutput,
        bool forConnectUdp,
        bool resendsOnSameConnection,
        CancellationToken cancellationToken)
    {
        try
        {
            return await HttpProxyTunnel.ReadReplyAsync(connection, forConnectUdp, IgnoresHeaderLinesWithoutColon(tunnel.Target), resendsOnSameConnection, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException canceled) when (HttpProxyTunnel.ReplyCutShortBy(canceled) is { } reply)
        {
            var storedHead = ConnectTunnelVerboseLines.UnfoldedHead(reply.Head.Span);
            CountReplyHead(tunnel, reply, storedHead.Length);
            ConnectTunnelVerboseLines.ReportReplyHead(tunnel.Target.Events, reply.Head.Span, [], reply.StatusCode, forConnectUdp);
            if (headOutput is not null)
            {
                await headOutput.WriteConnectReplyHeadAsync(storedHead, CancellationToken.None).ConfigureAwait(false);
            }

            throw;
        }
    }
}
