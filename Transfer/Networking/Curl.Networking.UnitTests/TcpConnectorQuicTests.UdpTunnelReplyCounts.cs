using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// What a QUIC connect through an HTTP proxy carries of the proxy's replies to its CONNECT-UDP - the status, the header
/// lines and the bytes behind <c>%{http_connect}</c>, <c>%{num_headers}</c> and <c>%{size_header}</c> - and what it ends
/// with (BL-7587, ADR-2037), measured with curl 8.24.0 on Windows and Linux with <c>--http3-only -p -x</c>.
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    [TestMethod]
    [DataRow("HTTP/1.1 403 No\r\nA: 1\r\nContent-Length: 0\r\n\r\n", CurlExitCode.CouldntConnect, "CONNECT-UDP tunnel failed, response 403", 403, 2, 44L, DisplayName = "refused")]
    [DataRow("HTTP/1.1 403 No\r\nA: 1\r\n b\r\nContent-Length: 0\r\n\r\n", CurlExitCode.CouldntConnect, "CONNECT-UDP tunnel failed, response 403", 403, 2, 46L, DisplayName = "a folded line")]
    [DataRow("HTTP/1.1 403 No\r\nA: 1\r\nContent-Length: x\r\n\r\n", CurlExitCode.WeirdServerReply, "Unsupported Content-Length value", 403, 2, 42L, DisplayName = "a Content-Length that is no number")]
    [DataRow("HTTP/1.1 200 OK\r\nA: 1\r\nbad\r\n\r\n", CurlExitCode.BadFunctionArgument, "Invalid response header", 200, 1, 23L, DisplayName = "a line without a colon")]
    [DataRow("garbage: x\r\n\r\n", CurlExitCode.WeirdServerReply, "Invalid response header", 0, 1, 12L, DisplayName = "a first line that is no status line")]
    [DataRow("HTTP/1.1 200 OK\r\nA: 1\r\nB", CurlExitCode.RecvError, "Proxy CONNECT aborted", 200, 1, 23L, DisplayName = "cut short")]
    [DataRow("", CurlExitCode.RecvError, "Proxy CONNECT aborted", 0, 0, 0L, DisplayName = "no reply")]
    public async Task ConnectMultiplexedAsync_UdpTunnelReplyOpensNoTunnel_CarriesItsStatusLinesAndBytes(string reply, CurlExitCode exitCode, string message, int status, int headers, long bytes)
    {
        var connector = TunnelConnector(_ => new ScriptedConnection(Encoding.Latin1.GetBytes(reply)));

        var result = await ConnectMultiplexedAsync(connector, TunnelTarget() with { SpeaksHttp = true });

        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        AssertConnectReply(result, status, headers, bytes);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_FailsOnHttpErrorStatusAndTheUdpTunnelIsRefused_EndsWithExit22()
    {
        var events = new RecordingTransferEvents();
        var connector = TunnelConnector(_ => new ScriptedConnection("HTTP/1.1 403 No\r\nContent-Length: 0\r\n\r\n"u8.ToArray()));

        var result = await ConnectMultiplexedAsync(connector, TunnelTarget(events) with { FailsOnHttpErrorStatus = true });

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("The requested URL returned error: 403", result.ErrorMessage);
        CollectionAssert.Contains(events.Info, "The requested URL returned error: 403");
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_FailsOnHttpErrorStatusAndA407OffersNothingToAnswer_WritesNoLineForExit22sOwnText()
    {
        var events = new RecordingTransferEvents();
        const string challenge = "HTTP/1.1 407 Auth\r\nProxy-Authenticate: Basic realm=\"r\"\r\nContent-Length: 0\r\n\r\n";
        var target = TunnelTarget(events) with { FailsOnHttpErrorStatus = true, Proxy = TunnelHttpProxy with { Credential = new System.Net.NetworkCredential("u", "p") } };

        var result = await ConnectMultiplexedAsync(TunnelConnector(_ => new ScriptedConnection(Encoding.Latin1.GetBytes(challenge))), target);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("HTTP response code said error", result.ErrorMessage);
        CollectionAssert.DoesNotContain(events.Info, "HTTP response code said error");
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenTheUdpTunnelOpens_CarriesTheReplyThatOpenedIt()
    {
        var result = await ConnectMultiplexedAsync(TunnelConnector(_ => new CapsuleQuicProxyConnection(UpgradeReply, Server())), TunnelTarget());

        await using var connection = result.Connection!;
        AssertConnectReply(result, 101, 3, UpgradeReply.Length);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenTheProxyClosesTheOpenTunnel_CarriesTheReplyThatOpenedIt()
    {
        var result = await ConnectMultiplexedAsync(TunnelConnector(_ => new CapsuleQuicProxyConnection(UpgradeReply, null)), TunnelTarget(), writesErrorMessage: false);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        AssertConnectReply(result, 101, 3, UpgradeReply.Length);
    }

    [TestMethod]
    [DataRow("HTTP/1.1 200 OK\r\nA: 1\r\nB", 23, 1, DisplayName = "in the middle of a header line")]
    [DataRow("HTTP/1.1 200 OK\r\n", 0, 0, DisplayName = "after the status line, which nothing follows")]
    [DataRow("HTTP/1.1 2", 0, 0, DisplayName = "in the middle of the status line")]
    [DataRow("", 0, 0, DisplayName = "before any reply")]
    public async Task ConnectMultiplexedAsync_WhenCancelledWhileTheReplyArrives_CarriesAndWritesTheLinesThatEnded(string reply, int bytes, int headers)
    {
        var events = new HeadRecordingTransferEvents();
        using var maxTime = new CancellationTokenSource();
        var proxy = new ScriptedConnection(Encoding.Latin1.GetBytes(reply)) { ExceptionAfterScript = new OperationCanceledException() };

        var canceled = await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await TunnelConnector(_ => proxy).ConnectMultiplexedAsync(TunnelTarget() with { Events = events }, maxTime.Token));

        var carried = ConnectResult.CarriedBy(canceled);
        Assert.IsNotNull(carried, "The proxy was connected, so curl counts the connection (BL-7598).");
        Assert.AreEqual(bytes > 0 ? 200 : 0, carried.ProxyConnectResponseCode);
        Assert.AreEqual(headers, carried.ConnectReplyHeadersStored);
        Assert.AreEqual((long)bytes, carried.ProxyConnectHeaderBytes);
        Assert.AreEqual(reply[..bytes], string.Concat(events.Heads));
    }

    private static void AssertConnectReply(MultiplexedConnectResult result, int status, int headers, long bytes)
    {
        Assert.AreEqual(status, result.ProxyConnectResponseCode);
        Assert.AreEqual(headers, result.ConnectReplyHeadersStored);
        Assert.AreEqual(bytes, result.ProxyConnectHeaderBytes);
    }
}
