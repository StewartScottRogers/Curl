using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins how <see cref="TcpConnector" /> hands each CONNECT reply head to events that write it
/// to the transfer's header output (<see cref="IConnectReplyHeadWritingEvents" />): curl 8.21.0
/// writes every complete head, a refusal's and a <c>407</c>'s too, and nothing of a reply it
/// gives up on (measured 2026-09-30, BL-613 Notes).
/// </summary>
public sealed partial class TcpConnectorTests
{
    [TestMethod]
    public async Task ConnectAsync_WhenTheEventsWriteConnectReplyHeads_GivesThemTheOpeningReplysHead()
    {
        // curl -p -x 127.0.0.1:18613 -i http://example.com/ wrote the reply head before the response's.
        const string reply = "HTTP/1.1 200 Connection established\r\nX-Proxy: yes\r\n\r\n";
        var proxyConnection = new ScriptedConnection(Encoding.Latin1.GetBytes(reply + "HTTP/1.1 200 OK\r\n"));
        var connector = CreateProxyConnector(proxyConnection, new FakeTlsProvider());
        var events = new HeadRecordingTransferEvents();

        var result = await ConnectLoggedAsync(connector, PlainTarget with { Events = events });

        Diagnostics.Assert("result.ExitCode", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(new[] { reply }, events.Heads);
    }

    [TestMethod]
    public async Task ConnectAsync_WhenTheReplyHeadHoldsAFoldedHeader_GivesTheEventsAndCountsItUnfolded()
    {
        // curl 8.23.0 -p -x ... -D - wrote "X: a b" on one line and counted 66 bytes (measured, STD-456).
        const string reply = "HTTP/1.1 200 Connection established\r\nX: a\r\n b\r\n\r\n";
        const string unfolded = "HTTP/1.1 200 Connection established\r\nX: a b\r\n\r\n";
        var proxyConnection = new ScriptedConnection(Encoding.Latin1.GetBytes(reply + "HTTP/1.1 200 OK\r\n"));
        var connector = CreateProxyConnector(proxyConnection, new FakeTlsProvider());
        var events = new HeadRecordingTransferEvents();

        var result = await connector.ConnectAsync(PlainTarget with { Events = events }, CancellationToken.None);

        CollectionAssert.AreEqual(new[] { unfolded }, events.Heads);
        Assert.AreEqual(unfolded.Length, result.ProxyConnectHeaderBytes);
    }
    [TestMethod]
    public async Task ConnectAsync_WhenFoldedHeaderLinesEndInBlanks_DropsThoseBlanksWhenJoining()
    {
        // Upstream test1941: "Server: from \r\n the\t\r\n\t\tconnect" is stored as "Server: from the connect".
        const string reply = "HTTP/1.1 200 Sure go ahead\r\nServer: from \r\n the\t\r\n\t\tconnect\r\n\r\n";
        const string unfolded = "HTTP/1.1 200 Sure go ahead\r\nServer: from the connect\r\n\r\n";
        var proxyConnection = new ScriptedConnection(Encoding.Latin1.GetBytes(reply + "HTTP/1.1 200 OK\r\n"));
        var connector = CreateProxyConnector(proxyConnection, new FakeTlsProvider());
        var events = new HeadRecordingTransferEvents();

        var result = await connector.ConnectAsync(PlainTarget with { Events = events }, CancellationToken.None);

        CollectionAssert.AreEqual(new[] { unfolded }, events.Heads);
        Assert.AreEqual(unfolded.Length, result.ProxyConnectHeaderBytes);
    }
    [TestMethod]
    public async Task ConnectAsync_WhenTheEventsWriteConnectReplyHeads_GivesThemARefusalsHead()
    {
        // curl -p -x 127.0.0.1:18613 -i http://example.com/ answered 403 wrote its head, then exit 7.
        var proxyConnection = new ScriptedConnection(Encoding.Latin1.GetBytes("HTTP/1.1 403 Forbidden\r\nContent-Length: 3\r\n\r\nno\n"));
        var connector = CreateProxyConnector(proxyConnection, new FakeTlsProvider());
        var events = new HeadRecordingTransferEvents();

        var result = await ConnectLoggedAsync(connector, PlainTarget with { Events = events });

        Diagnostics.Assert("result.ExitCode", CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        CollectionAssert.AreEqual(new[] { "HTTP/1.1 403 Forbidden\r\nContent-Length: 3\r\n\r\n" }, events.Heads);
    }

    [TestMethod]
    public async Task ConnectAsync_WhenTheEventsWriteConnectReplyHeads_GivesThemEachReplyOfAnAnsweredChallenge()
    {
        const string challenge = "HTTP/1.1 407 Proxy Authentication Required\r\nProxy-Authenticate: Digest realm=\"r\", nonce=\"abc\", qop=\"auth\"\r\nContent-Length: 6\r\n\r\n";
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(challenge + "denied" + EstablishedReply));
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Digest, connection);
        var events = new HeadRecordingTransferEvents();

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { Events = events });

        Diagnostics.Assert("result.ExitCode", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(new[] { challenge, EstablishedReply }, events.Heads);
    }

    [TestMethod]
    public async Task ConnectAsync_ThroughATunnelWhoseReplyHolds3Headers_CarriesTheCountInTheResult()
    {
        const string reply = "HTTP/1.1 200 Connection established\r\nX-A: 1\r\nX-B: 2\r\nX-C: 3\r\n\r\n";
        var proxyConnection = new ScriptedConnection(Encoding.Latin1.GetBytes(reply));
        var connector = CreateProxyConnector(proxyConnection, new FakeTlsProvider());

        var result = await ConnectLoggedAsync(connector, PlainTarget);

        Diagnostics.Assert("result.ExitCode", CurlExitCode.Ok, result.ExitCode);
        Diagnostics.Assert("connect reply headers stored", 3, result.ConnectReplyHeadersStored);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(3, result.ConnectReplyHeadersStored);
    }

    [TestMethod]
    public async Task ConnectAsync_ThroughATunnelOpenedByOneReply_CarriesItsHeadsBytesInTheResult()
    {
        // Upstream test1288's proxy reply: 61 bytes that curl 8.21.0 adds to %{size_header}.
        const string reply = "HTTP/1.1 200 Mighty fine indeed\r\nServer: test tunnel 2000\r\n\r\n";
        var proxyConnection = new ScriptedConnection(Encoding.Latin1.GetBytes(reply + "HTTP/1.1 200 OK\r\n"));
        var connector = CreateProxyConnector(proxyConnection, new FakeTlsProvider());

        var result = await ConnectLoggedAsync(connector, PlainTarget);

        Diagnostics.Assert("proxy connect header bytes", 61L, result.ProxyConnectHeaderBytes);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(61L, result.ProxyConnectHeaderBytes);
    }

    [TestMethod]
    public async Task ConnectAsync_ThroughATunnelOpenedAfterA407_CarriesBothRepliesHeadBytesInTheResult()
    {
        const string challenge = "HTTP/1.1 407 Proxy Authentication Required\r\nProxy-Authenticate: Digest realm=\"r\", nonce=\"abc\", qop=\"auth\"\r\nContent-Length: 6\r\n\r\n";
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(challenge + "denied" + EstablishedReply));
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Digest, connection);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget);

        long expected = challenge.Length + EstablishedReply.Length;
        Diagnostics.Assert("proxy connect header bytes", expected, result.ProxyConnectHeaderBytes);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(expected, result.ProxyConnectHeaderBytes);
    }

    [TestMethod]
    public async Task ConnectAsync_WhenAClosingChallengeIsFollowedByAConnectionTheProxyClosesUnanswered_KeepsTheChallengesStatusHeadersAndBytes()
    {
        // STD-168: --proxy-anyauth against a proxy that answers 407 and closes, every time: curl prints [56 407 2 N].
        var first = new ScriptedConnection(Encoding.Latin1.GetBytes(DigestChallengeClosing));
        var second = new ScriptedConnection([]);
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Digest, first, second);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget);

        Diagnostics.Assert("exit code, status, headers, bytes", (CurlExitCode.RecvError, 407, 3, (long)DigestChallengeClosing.Length), (result.ExitCode, result.ProxyConnectResponseCode, result.ConnectReplyHeadersStored, result.ProxyConnectHeaderBytes));
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(407, result.ProxyConnectResponseCode);
        Assert.AreEqual(3, result.ConnectReplyHeadersStored);
        Assert.AreEqual((long)DigestChallengeClosing.Length, result.ProxyConnectHeaderBytes);
    }

    [TestMethod]
    public async Task ConnectAsync_WhenTheProxyRefusesTheConnect_CarriesTheRepliesHeaderCountAndBytesInTheFailure()
    {
        // STD-144: curl prints [7 2 59] for %{exitcode} %{num_headers} %{size_header} after this reply.
        const string reply = "HTTP/1.1 403 Forbidden\r\nContent-Length: 4\r\nX-Proxy: yes\r\n\r\nnope";
        var proxyConnection = new ScriptedConnection(Encoding.Latin1.GetBytes(reply));
        var connector = CreateProxyConnector(proxyConnection, new FakeTlsProvider());

        var result = await ConnectLoggedAsync(connector, PlainTarget);

        Diagnostics.Assert("result.ExitCode", CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(2, result.ConnectReplyHeadersStored);
        Assert.AreEqual(59L, result.ProxyConnectHeaderBytes);
    }

    [TestMethod]
    public async Task ConnectAsync_WhenTheHandshakeInsideTheTunnelFails_ReturnsTheFailureWithTheReplysHeaderCount()
    {
        // curl 8.21.0 prints %{num_headers} 2 for a failed handshake behind a CONNECT reply of two headers (BL-6111).
        const string reply = "HTTP/1.1 200 Connection established\r\nX-A: 1\r\n\r\n";
        var proxyConnection = new ScriptedConnection(Encoding.Latin1.GetBytes(reply));
        var tlsProvider = new FakeTlsProvider { FailureToReturn = ConnectResult.Failed(CurlExitCode.SslConnectError, "handshake refused") };
        var connector = CreateProxyConnector(proxyConnection, tlsProvider);

        var result = await ConnectLoggedAsync(connector, new ConnectTarget("example.com", 443, UseTls: true) { Proxy = HttpProxy });

        Diagnostics.Assert("result.ExitCode", CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.IsNull(result.Connection);
        Assert.AreEqual(1, result.ConnectReplyHeadersStored);
    }

    [TestMethod]
    public async Task ConnectAsync_WhenTheProxyClosesBeforeItsHeaderBlockEnds_GivesTheEventsTheLinesThatEnded()
    {
        var proxyConnection = new ScriptedConnection(Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\n"));
        var connector = CreateProxyConnector(proxyConnection, new FakeTlsProvider());
        var events = new HeadRecordingTransferEvents();

        var result = await ConnectLoggedAsync(connector, PlainTarget with { Events = events });

        Diagnostics.Assert("result.ExitCode", CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.HasCount(1, events.Heads);
    }

    [TestMethod]
    [DataRow("HTTP/1.1 200 OK\r\nA: 1\r\nB", 23, 1)]
    [DataRow("HTTP/1.1 2", 0, 0)]
    public async Task ConnectAsync_WhenCancelledWhileTheReplyArrives_WritesShowsAndCarriesTheLinesThatEnded(string reply, int bytes, int headers)
    {
        // curl 8.24.0 -m 2 -p -x ... -i: the ended lines, %{http_connect} 200, %{size_header} 23, %{num_headers} 1 (measured, BL-7587).
        var events = new HeadRecordingTransferEvents();
        var proxyConnection = new ScriptedConnection(Encoding.Latin1.GetBytes(reply)) { ExceptionAfterScript = new OperationCanceledException() };
        var connector = CreateProxyConnector(proxyConnection, new FakeTlsProvider());

        var canceled = await Assert.ThrowsAsync<OperationCanceledException>(async () => await ConnectLoggedAsync(connector, PlainTarget with { Events = events }));

        var carried = ConnectResult.CarriedBy(canceled)!;
        Assert.AreEqual(reply[..bytes], string.Concat(events.Heads));
        Assert.AreEqual(bytes > 0 ? 200 : 0, carried.ProxyConnectResponseCode);
        Assert.AreEqual(headers, carried.ConnectReplyHeadersStored);
        Assert.AreEqual((long)bytes, carried.ProxyConnectHeaderBytes);
    }

    [TestMethod]
    public async Task ConnectAsync_WhenCancelledWhileTheReplyArrives_ShowsTheLinesThatEnded()
    {
        var events = new RecordingTransferEvents();
        var proxyConnection = new ScriptedConnection("HTTP/1.1 200 OK\r\nA: 1\r\nB"u8.ToArray()) { ExceptionAfterScript = new OperationCanceledException() };

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await CreateProxyConnector(proxyConnection, new FakeTlsProvider()).ConnectAsync(PlainTarget with { Events = events }, CancellationToken.None));

        CollectionAssert.AreEqual(new[] { "< HTTP/1.1 200 OK", "< A: 1" }, events.Transcript.Where(line => line.StartsWith("< ", StringComparison.Ordinal)).ToArray());
    }
}
