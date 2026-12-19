using System.Net;
using System.Text;
using Curl.Original.Protocol.Rtsp.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Rtsp;

/// <summary>
/// Pins STD-510: the RTSP <c>-v</c> lines curl 8.24.0 writes that Curl did not (measured with
/// <c>curlimages/curl:8.24.0</c> against a scripted server): <c>Server auth using</c> before the first request, the data of
/// a 101's trailing bytes, the refused status line after an interim reply, the timeout's two lines, and the blank line
/// after the ignored body of a 401.
/// </summary>
[TestClass]
public sealed class FitnessStd510Tests
{
    private const string Url = "rtsp://127.0.0.1:47951/x";

    private const string Final = "RTSP/1.0 200 OK\r\nCSeq: 1\r\nContent-Length: 0\r\n\r\n";

    [TestMethod]
    public async Task ExecuteAsync_BasicValueOnTheFirstRequest_ReportsServerAuthUsingBeforeTheRequest()
    {
        RecordingTransferEvents events = new();

        await Handler(new ScriptedConnection(Bytes(Final)), new RecordingAuthenticator("Basic YTpi")).ExecuteAsync(Context(events, new NetworkCredential("a", "b")));

        Assert.AreEqual("* Server auth using Basic with user 'a'", events.Transcript[0]);
        Assert.StartsWith("> OPTIONS", events.Transcript[1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_DigestTheOnlySchemeWithCredentials_ReportsServerAuthUsingDigestBeforeAnyValue()
    {
        RecordingTransferEvents events = new();
        HttpRequestOptions digest = new() { AuthSchemes = HttpAuthSchemes.Digest };

        await Handler(new ScriptedConnection(Bytes(Final)), new RecordingAuthenticator()).ExecuteAsync(Context(events, new NetworkCredential("a", "b"), digest));

        Assert.AreEqual("* Server auth using Digest with user 'a'", events.Transcript[0]);
        Assert.StartsWith("> OPTIONS", events.Transcript[1]);
    }

    [TestMethod]
    [DataRow(HttpAuthSchemes.Digest, false, DisplayName = "--digest without -u")]
    [DataRow(HttpAuthSchemes.Any, true, DisplayName = "--anyauth before a challenge")]
    [DataRow(HttpAuthSchemes.Basic, true, DisplayName = "-u whose authenticator sends no value")]
    public async Task ExecuteAsync_NoSchemePickedBeforeTheFirstRequest_ReportsNoServerAuthUsing(HttpAuthSchemes schemes, bool hasCredentials)
    {
        RecordingTransferEvents events = new();
        NetworkCredential? credentials = hasCredentials ? new NetworkCredential("a", "b") : null;

        await Handler(new ScriptedConnection(Bytes(Final)), new RecordingAuthenticator()).ExecuteAsync(Context(events, credentials, new HttpRequestOptions { AuthSchemes = schemes }));

        Assert.IsFalse(events.Info.Any(line => line.StartsWith("Server auth", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ExecuteAsync_SwitchingProtocolsReplyWithBytesAfterIt_ReportsThoseBytesAsReceivedDataBeforeTheFailure()
    {
        RecordingTransferEvents events = new();
        string reply = "RTSP/1.0 101 Foo\r\nCSeq: 1\r\n\r\n" + Final;

        TransferResult result = await Handler(new ScriptedConnection(Bytes(reply)), new RecordingAuthenticator()).ExecuteAsync(Context(events));

        Assert.AreEqual(CurlExitCode.GotNothing, result.ExitCode);
        string[] tail = [.. events.Transcript.SkipWhile(line => line != "< RTSP/1.0 101 Foo\r\n")];
        CollectionAssert.AreEqual(new[] { "< RTSP/1.0 101 Foo\r\n", "< CSeq: 1\r\n", "< \r\n", $"{{ {Final.Length}", "* Empty reply from server", "* shutting down connection #0" }, tail);
    }

    [TestMethod]
    public async Task ExecuteAsync_SwitchingProtocolsReplyWithNothingAfterIt_ReportsNoReceivedData()
    {
        RecordingTransferEvents events = new();

        await Handler(new ScriptedConnection(Bytes("RTSP/1.0 101 Foo\r\nCSeq: 1\r\n\r\n")), new RecordingAuthenticator()).ExecuteAsync(Context(events));

        Assert.IsFalse(events.Transcript.Any(line => line.StartsWith("{ ", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ExecuteAsync_InterimReplyAnnouncingABodyThenAnInvalidStatusLine_ReportsAndWritesTheRefusedLineAfterTheMessage()
    {
        RecordingTransferEvents events = new();
        MemoryStream headers = new();
        string reply = "RTSP/1.0 100 Continue\r\nCSeq: 1\r\nContent-Length: 3\r\n\r\nabc" + Final;
        TransferContext context = Context(events, headerOutput: headers);

        TransferResult result = await Handler(new ScriptedConnection(Bytes(reply)), new RecordingAuthenticator()).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        string[] tail = [.. events.Transcript.SkipWhile(line => line != "* Invalid status line")];
        CollectionAssert.AreEqual(new[] { "* Invalid status line", "< abcRTSP/1.0 200 OK\r\n", "* closing connection #0" }, tail);
        Assert.EndsWith("\r\n\r\nabcRTSP/1.0 200 OK\r\n", Encoding.Latin1.GetString(headers.ToArray()));
    }

    [TestMethod]
    public async Task ExecuteAsync_StatusLineRefusedWithNoInterimReply_ReportsNoRefusedLine()
    {
        RecordingTransferEvents events = new();

        TransferResult result = await Handler(new ScriptedConnection(Bytes("RTSP/1.0 abc\r\nCSeq: 1\r\n\r\n")), new RecordingAuthenticator()).ExecuteAsync(Context(events));

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.IsFalse(events.Transcript.Any(line => line.Contains("RTSP/1.0 abc", StringComparison.Ordinal) && line.StartsWith("< ", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ExecuteAsync_TimeoutWhileWaitingForTheReply_PutsTheClosingLineOnTheCancellation()
    {
        using CancellationTokenSource cancellation = new();
        CancelOnReadConnection server = new(cancellation);

        OperationCanceledException cancelled = await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await Handler(server, new RecordingAuthenticator()).ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream(), CancellationToken = cancellation.Token }));

        Assert.AreEqual("closing connection #0", cancelled.Data["Curl.Engine.ClosingConnectionLine"]);
    }

    [TestMethod]
    public async Task ExecuteAsync_ChallengeAnswered_ReportsTheBlankLineAfterTheIgnoredBodyLinesAndNoBody()
    {
        RecordingTransferEvents events = new();
        MemoryStream output = new();
        ScriptedConnection server = new(
            Bytes("RTSP/1.0 401 Unauthorized\r\nCSeq: 1\r\nWWW-Authenticate: Basic realm=\"r\"\r\nContent-Length: 4\r\n\r\nnope"),
            Bytes("RTSP/1.0 200 OK\r\nCSeq: 2\r\nContent-Length: 0\r\n\r\n"));
        TransferContext context = Context(events, new NetworkCredential("a", "b"), output: output);

        TransferResult result = await Handler(server, new BasicAnswerAuthenticator()).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        string[] head = [.. events.Transcript.SkipWhile(line => !line.StartsWith("< Content-Length: 4", StringComparison.Ordinal)).Take(4)];
        CollectionAssert.AreEqual(new[] { "< Content-Length: 4\r\n", "* Ignoring the response-body", "* setting size while ignoring", "< \r\n" }, head);
        Assert.IsFalse(events.Transcript.Any(line => line.StartsWith("{ ", StringComparison.Ordinal)));
        Assert.AreEqual(0, output.Length);
    }

    private static byte[] Bytes(string text) => Encoding.Latin1.GetBytes(text);

    private static TransferContext Context(RecordingTransferEvents events, NetworkCredential? credentials = null, HttpRequestOptions? http = null, Stream? output = null, Stream? headerOutput = null) =>
        new() { Url = CurlUrl.Parse(Url), Output = output ?? new MemoryStream(), HeaderOutput = headerOutput, Events = events, Credentials = credentials, Http = http };

    private static RtspProtocolHandler Handler(IConnection server, IHttpAuthenticator authenticator) =>
        new(new RecordingConnector(ConnectResult.Connected(server)), authenticator, null, null, new RtspSessionState());

    /// <summary>Answers a challenge with a Basic value and sends nothing before one.</summary>
    private sealed class BasicAnswerAuthenticator : IHttpAuthenticator
    {
        public string? CreateAuthorization(HttpAuthRequest request, IReadOnlyList<string> challenges) =>
            challenges.Count == 0 ? null : "Basic YTpi";
    }

    /// <summary>Takes the request, then cancels the transfer when the reply is read, as <c>-m</c> passing does.</summary>
    private sealed class CancelOnReadConnection(CancellationTokenSource cancellation) : IConnection
    {
        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            await cancellation.CancelAsync();
            cancellationToken.ThrowIfCancellationRequested();
            return 0;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
