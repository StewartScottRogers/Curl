using System.Net;
using System.Text;
using Curl.Original.Protocol.Rtsp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Rtsp;

/// <summary>
/// Pins STD-467: the request sent again to answer a <c>401</c> counts as a follow (<c>%{num_redirects}</c> 1) and
/// reports the lines curl 8.23.0 writes between the two requests: the ignored body, the connection left intact, the
/// URL issued again, the connection reused and the authentication used.
/// </summary>
[TestClass]
public sealed class FitnessStd467Tests
{
    private const string Url = "rtsp://127.0.0.1:47951/x";

    [TestMethod]
    public async Task ExecuteAsync_BasicChallengeAnswered_CountsTheRetryAndReportsCurlsLines()
    {
        var server = new ScriptedConnection(
            Bytes("RTSP/1.0 401 Unauthorized\r\nCSeq: 1\r\nWWW-Authenticate: Basic realm=\"r\"\r\nContent-Length: 0\r\n\r\n"),
            Bytes("RTSP/1.0 200 OK\r\nCSeq: 2\r\nContent-Length: 2\r\n\r\nok"));
        var events = new RecordingTransferEvents();

        TransferResult result = await Handler(server).ExecuteAsync(Context(events, new NetworkCredential("a", "b")));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(200, result.Report?.ResponseCode);
        Assert.AreEqual(1, result.Report?.RedirectCount);
        string[] between = [.. events.Info.SkipWhile(line => line != "Ignoring the response-body").Take(6)];
        CollectionAssert.AreEqual(
            new[]
            {
                "Ignoring the response-body",
                "setting size while ignoring",
                "Connection #0 to host 127.0.0.1:47951 left intact",
                $"Issue another request to this URL: '{Url}'",
                "Server auth using Basic with user 'a'",
                "Request completely sent off",
            },
            between);
        ConnectionReusedEvent reused = events.Reused.Single();
        Assert.AreEqual("rtsp", reused.Scheme);
        Assert.AreEqual(47951, reused.Port);
    }

    [TestMethod]
    public async Task ExecuteAsync_ChallengeAnsweredWithNoContentLength_IgnoresTheBodyWithoutSettingItsSize()
    {
        var server = new ScriptedConnection(
            Bytes("RTSP/1.0 401 Unauthorized\r\nCSeq: 1\r\nWWW-Authenticate: Basic realm=\"r\"\r\n\r\n"),
            Bytes("RTSP/1.0 200 OK\r\nCSeq: 2\r\n\r\n"));
        var events = new RecordingTransferEvents();

        await Handler(server).ExecuteAsync(Context(events, new NetworkCredential("a", "b")));

        CollectionAssert.Contains(events.Info, "Ignoring the response-body");
        CollectionAssert.DoesNotContain(events.Info, "setting size while ignoring");
    }

    [TestMethod]
    public async Task ExecuteAsync_ReplyWithoutAChallenge_CountsNoFollowAndReportsNoRetryLines()
    {
        var server = new ScriptedConnection(Bytes("RTSP/1.0 200 OK\r\nCSeq: 1\r\nContent-Length: 0\r\n\r\n"));
        var events = new RecordingTransferEvents();

        TransferResult result = await Handler(server).ExecuteAsync(Context(events, new NetworkCredential("a", "b")));

        Assert.AreEqual(0, result.Report?.RedirectCount);
        Assert.IsFalse(events.Info.Any(line => line.StartsWith("Issue another", StringComparison.Ordinal) || line.StartsWith("Server auth", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ExecuteAsync_RetryOnTheDefaultPortCannotBeSent_CountsTheFollowAndReportsThePortRtspUses()
    {
        var server = new SecondWriteFailingConnection(Bytes("RTSP/1.0 401 Unauthorized\r\nCSeq: 1\r\nWWW-Authenticate: Basic realm=\"r\"\r\n\r\n"));
        var events = new RecordingTransferEvents();
        var context = new TransferContext { Url = CurlUrl.Parse("rtsp://127.0.0.1/x"), Output = new MemoryStream(), Events = events, Credentials = new NetworkCredential("a", "b") };

        TransferResult result = await Handler(server).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual(1, result.Report?.RedirectCount);
        CollectionAssert.Contains(events.Info, "Connection #0 to host 127.0.0.1:554 left intact");
        Assert.AreEqual(554, events.Reused.Single().Port);
    }

    private static byte[] Bytes(string text) => Encoding.Latin1.GetBytes(text);

    private static TransferContext Context(RecordingTransferEvents events, NetworkCredential credentials) =>
        new() { Url = CurlUrl.Parse(Url), Output = new MemoryStream(), Events = events, Credentials = credentials };

    private static RtspProtocolHandler Handler(IConnection server) =>
        new(new RecordingConnector(ConnectResult.Connected(server)), new BasicAnswerAuthenticator(), null, null, new RtspSessionState());

    /// <summary>Replies from a script and fails the second write, the retry's request.</summary>
    private sealed class SecondWriteFailingConnection(params byte[][] reads) : IConnection
    {
        private readonly ScriptedConnection inner = new(reads);

        private int writes;

        public bool IsSecure => false;

        public System.Net.EndPoint? RemoteEndPoint => null;

        public void MarkReusable() => inner.MarkReusable();

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => inner.ReadAsync(buffer, cancellationToken);

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) =>
            ++writes == 2 ? throw new IOException("write failed") : inner.WriteAsync(buffer, cancellationToken);

        public ValueTask FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }

    /// <summary>Answers a challenge with a Basic value for the user <c>a</c> and sends nothing before one.</summary>
    private sealed class BasicAnswerAuthenticator : IHttpAuthenticator
    {
        public string? CreateAuthorization(HttpAuthRequest request, IReadOnlyList<string> challenges) =>
            challenges.Count == 0 ? null : "Basic YTpi";
    }
}
