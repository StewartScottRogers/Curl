using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// A CONNECT or CONNECT-UDP reply whose head a time limit cut short: the lines that had ended are shown, written and
/// counted before the cancellation goes on, as curl 8.24.0 does (measured on Windows and Linux, BL-7587, ADR-2037).
/// An output that fails leaves the cancellation in place (BL-7613); one that takes nothing is waited for, as curl waits.
/// </summary>
public sealed partial class TcpConnector
{
    // Does nothing unless exception is a cancellation that came after a line of the reply's head had ended.
    private static async ValueTask KeepCutShortReplyHeadAsync(Exception exception, TunnelRequest tunnel, IConnectReplyHeadWritingEvents? headOutput, bool forConnectUdp)
    {
        if (exception is not OperationCanceledException canceled || HttpProxyTunnel.ReplyCutShortBy(canceled) is not { } reply)
        {
            return;
        }

        var storedHead = ConnectTunnelVerboseLines.UnfoldedHead(reply.Head.Span);
        CountReplyHead(tunnel, reply, storedHead.Length);
        ConnectTunnelVerboseLines.ReportReplyHead(tunnel.Target.Events, reply.Head.Span, [], reply.StatusCode, forConnectUdp);
        if (headOutput is not null)
        {
            try
            {
                await headOutput.WriteConnectReplyHeadAsync(storedHead, CancellationToken.None).ConfigureAwait(false);
            }
            catch (IOException)
            {
                // The output has said so itself. The time limit still ends the transfer, and the caller still disposes.
            }
        }
    }
}
