using System.Text;

using Curl.Networking.Fakes;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// A proxy that closes the connection inside its reply to a CONNECT, as curl 8.24.0 answers it on Windows and Linux
/// (measured, BL-7096, STD-564): a <c>407</c> that leaves a scheme curl knows, to a CONNECT that carried a
/// <c>Proxy-Authorization</c> line, is a refusal, exit 7; any other is <c>Proxy CONNECT aborted</c>, exit 56.
/// </summary>
public sealed partial class TcpConnectorTests
{
    private const string ClosedLine = "* Proxy CONNECT connection closed";

    private const string AbortedLine = "* Proxy CONNECT aborted";

    private const string CutChunkedBody = "Transfer-Encoding: chunked\r\n\r\n5\r\nhel";

    private const string CutLengthBody = "Content-Length: 9\r\n\r\nabc";

    [TestMethod]
    [DataRow(DigestOnly, CutChunkedBody, DisplayName = "Digest, chunked")]
    [DataRow(DigestOnly, CutLengthBody, DisplayName = "Digest, Content-Length")]
    [DataRow("Negotiate", CutChunkedBody, DisplayName = "Negotiate, chunked")]
    [DataRow("Bearer", CutChunkedBody, DisplayName = "Bearer, chunked")]
    [DataRow("Foo, digest", CutChunkedBody, DisplayName = "Foo and Digest in one line, chunked")]
    [DataRow(DigestOnly, "X-A: 1\r\nX-B", DisplayName = "Digest, the head cut short")]
    public async Task ConnectAsync_WhenTheProxyCutsShortA407OfferingAnotherKnownScheme_FailsWithExit7(string challenge, string rest)
    {
        var events = new RecordingTransferEvents();
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Basic, RefusalConnection(challenge, rest, staysOpen: false));

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { Events = events });

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("CONNECT tunnel failed, response 407", result.ErrorMessage);
        Assert.AreEqual(407, result.ProxyConnectResponseCode);
        CollectionAssert.AreEqual(new[] { ClosedLine, "* CONNECT tunnel failed, response 407" }, events.Transcript.TakeLast(2).ToArray());
    }

    [TestMethod]
    [DataRow("Foo", CutChunkedBody, DisplayName = "Foo, chunked")]
    [DataRow("Foo", CutLengthBody, DisplayName = "Foo, Content-Length")]
    [DataRow("NTLM", CutChunkedBody, DisplayName = "NTLM, chunked")]
    [DataRow(null, CutChunkedBody, DisplayName = "no scheme, chunked")]
    [DataRow(BasicAgain, "X-A: 1\r\n", DisplayName = "the refused Basic alone, the head cut short")]
    [DataRow("Digest realm=\"p\", Basic realm=\"p\"", "X-A: 1\r\n", DisplayName = "Digest before the refused Basic, the head cut short")]
    public async Task ConnectAsync_WhenTheProxyCutsShortA407LeavingNoKnownScheme_FailsWithExit56(string? challenge, string rest)
    {
        var events = new RecordingTransferEvents();
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Basic, RefusalConnection(challenge, rest, staysOpen: false));

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { Events = events });

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("Proxy CONNECT aborted", result.ErrorMessage);
        Assert.AreEqual(407, result.ProxyConnectResponseCode);
        Assert.AreEqual(AbortedLine, events.Transcript[^1]);
    }

    [TestMethod]
    [DataRow("Proxy-Authorization: Foo x", CurlExitCode.CouldntConnect, DisplayName = "a line of --proxy-header")]
    [DataRow("proxy-authorization;", CurlExitCode.CouldntConnect, DisplayName = "an empty line of --proxy-header")]
    [DataRow("X-A: 1", CurlExitCode.RecvError, DisplayName = "no Proxy-Authorization line")]
    public async Task ConnectAsync_WhenTheProxyCutsShortA407_DecidesByTheProxyAuthorizationLineSent(string proxyHeader, CurlExitCode expected)
    {
        var connector = new TcpConnector(
            new FakeDnsResolver(ProxyAddress),
            new FakeTcpDialer { DialOutcome = _ => RefusalConnection(DigestOnly, CutChunkedBody, staysOpen: false) },
            new FakeTlsProvider(),
            new ManualTimeProvider(),
            HttpProxyTunnelOptions.Default with { ProxyHeaders = [proxyHeader] });

        var result = await ConnectLoggedAsync(connector, TunnelTarget);

        Assert.AreEqual(expected, result.ExitCode);
    }

    [TestMethod]
    public async Task ConnectAsync_WhenAChunkedBodyReadFailsAfterA407OfferingDigest_FailsWithExit56()
    {
        // A reset is no mere close.
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(RefusalOf(DigestOnly, CutChunkedBody))) { ExceptionAfterScript = new IOException("reset") };
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Basic, connection);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
    }

    [TestMethod]
    [DataRow(CutLengthBody, DisplayName = "a Content-Length body")]
    [DataRow(CutChunkedBody, DisplayName = "a chunked body")]
    [DataRow("X-A: 1\r\n", DisplayName = "the head")]
    public async Task ConnectAsync_WithProxyAnyauth_WhenTheProxyCutsShortTheRefusalOfDigest_AnswersWithBasicOnANewConnection(string rest)
    {
        var events = new RecordingTransferEvents();
        var refused = new ScriptedConnection(Encoding.Latin1.GetBytes(RefusalOf(DigestOnly, "Content-Length: 0\r\n\r\n") + RefusalOf("Basic realm=\"p\"", rest)));
        var redialed = new ScriptedConnection(Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\n\r\n"));
        var (connector, dialer) = CreateAuthenticatingConnector(HttpAuthSchemes.Basic | HttpAuthSchemes.Digest, refused, redialed);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { Events = events });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.HasCount(2, dialer.DialedEndPoints);
        Assert.AreEqual("* Connect me again please", events.Transcript[events.Transcript.IndexOf(ClosedLine) + 1]);
        Assert.Contains("Proxy-Authorization: Basic ", Encoding.Latin1.GetString([.. redialed.Written]));
    }

    [TestMethod]
    [DataRow("HTTP/1.1 200 OK\r\nX-A: 1\r\nX-", 200, 1, 25, DisplayName = "cut inside a header line")]
    [DataRow("HTTP/1.1 403 No\r\n", 403, 0, 17, DisplayName = "cut after the status line")]
    [DataRow("HTTP/1.1 40", 0, 0, 0, DisplayName = "cut inside the status line")]
    public async Task ConnectAsync_WhenTheProxyCutsShortItsReplyHead_KeepsTheStatusAndTheLinesThatEnded(string head, int statusCode, int headers, long headerBytes)
    {
        var events = new RecordingTransferEvents();
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Basic, new ScriptedConnection(Encoding.Latin1.GetBytes(head)));

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { Events = events });

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(statusCode, result.ProxyConnectResponseCode);
        Assert.AreEqual(headers, result.ConnectReplyHeadersStored);
        Assert.AreEqual(headerBytes, result.ProxyConnectHeaderBytes);
        Assert.AreEqual(AbortedLine, events.Transcript[^1]);
    }
}
