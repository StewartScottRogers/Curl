using Curl.Protocol.Abstractions;

namespace Curl.Networking;

public sealed partial class TcpConnector
{
    /// <summary>The lowest status <c>-f</c> fails a transfer for.</summary>
    private const int LowestHttpErrorStatus = 400;

    /// <summary>curl's own text of exit 22, which a failure without a message of its own ends with.</summary>
    private const string HttpResponseCodeSaidError = "HTTP response code said error";

    // The failure of a CONNECT the proxy did not open: the reply's own failure, which keeps its exit code whatever its
    // status, or the refusal of a reply read whole. This is the one place that decides whether -f ends the transfer with
    // exit 22 for the status; a protocol handler passes the result on (measured with curl 8.24.0, BL-7588, ADR-2035).
    private static ConnectResult TunnelFailure(HttpProxyTunnelReply reply, string? firstSspiFailure, ConnectTarget target, long headBytes, (int StatusCode, int HeaderCount) lastWrittenReply, bool negotiateFailed)
    {
        if (reply.FailureMessage is { } failureMessage)
        {
            return ConnectResult.Failed(reply.FailureExitCode, firstSspiFailure ?? failureMessage, null, 0, lastWrittenReply.StatusCode, connectReplyHeadersStored: lastWrittenReply.HeaderCount, proxyConnectHeaderBytes: headBytes);
        }

        var authenticationProblem = negotiateFailed || reply.DrewAuthenticationProblem;
        var (exitCode, message) = RefusalOf(target, "CONNECT", reply.StatusCode, authenticationProblem);
        if (message != HttpResponseCodeSaidError)
        {
            target.Events.ReportInfo(message);
        }

        return ConnectResult.Failed(exitCode, firstSspiFailure ?? message, null, 0, reply.StatusCode, connectReplyHeadersStored: reply.HeaderCount, proxyConnectHeaderBytes: headBytes);
    }

    // How curl ends a CONNECT or CONNECT-UDP, the method, whose reply it read whole: exit 7, unless -f fails the transfer on
    // the status first, which names the status, or gives exit 22's own text, and no -v line, after an authentication problem
    // (STD-227, BL-6049; CONNECT-UDP measured with curl 8.24.0, BL-7587).
    private static (CurlExitCode ExitCode, string Message) RefusalOf(ConnectTarget target, string method, int statusCode, bool authenticationProblem)
    {
        if (!target.FailsOnHttpErrorStatus || statusCode < LowestHttpErrorStatus)
        {
            return (CurlExitCode.CouldntConnect, $"{method} tunnel failed, response {statusCode}");
        }

        return (CurlExitCode.HttpReturnedError, authenticationProblem ? HttpResponseCodeSaidError : $"The requested URL returned error: {statusCode}");
    }
}
