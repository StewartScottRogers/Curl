using System.Net;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins the <c>-v</c> lines of an HTTP/2 upload that is given up while it is being sent, because its 401 is answered with a
/// second request or <c>-L</c> follows its redirect, to those curl 8.24.0 writes (measured, BL-7436 Notes). The server opens no
/// more window than the first 65535 bytes, answers once they are sent, and takes the second request whole.
/// </summary>
[TestClass]
public sealed class Http2UploadGivenUpVerboseTests
{
    private const string Rewind = "* Need to rewind upload for next request";

    private const string TossedAway = "* Keep sending data to get tossed away";

    private const string StopSending = "* HTTP error before end of send, stop sending";

    private const string AbortUpload = "* abort upload";

    private const string Ignoring = "* Ignoring the response-body";

    private const string SettingSize = "* setting size while ignoring";

    private const string LeftIntact = "* Connection #0 to host h:80 left intact";

    private static readonly HeaderField Challenge = new("www-authenticate", "Digest realm=\"r\"");

    [TestMethod]
    public async Task ExecuteAsync_ChallengeDuringTheUpload_SaysTheUploadIsClosedAndAborted()
    {
        string[] lines = await LinesOfTheFirstResponseAsync(200_000, "401", Challenge);

        CollectionAssert.AreEqual(
            new[] { "< www-authenticate: Digest realm=\"r\"", Rewind, "* close instead of sending 134464 more bytes", TossedAway, Ignoring, SettingSize, "< ", "* abort upload after having sent 65536 bytes", LeftIntact },
            lines,
            string.Join(" | ", lines));
    }

    [TestMethod]
    public async Task ExecuteAsync_ChallengeWithFewerThan2000BytesLeft_NeitherClosesNorAborts()
    {
        string[] lines = await LinesOfTheFirstResponseAsync(66_000, "401", Challenge);

        CollectionAssert.AreEqual(
            new[] { "< www-authenticate: Digest realm=\"r\"", Rewind, TossedAway, Ignoring, "< ", LeftIntact },
            lines,
            string.Join(" | ", lines));
    }

    [TestMethod]
    public async Task ExecuteAsync_FollowedRedirectDuringTheUpload_IgnoresTheResponseBodyLast()
    {
        string[] lines = await LinesOfTheFirstResponseAsync(200_000, "302", new HeaderField("location", "/y"));

        CollectionAssert.AreEqual(
            new[] { Rewind, "* close instead of sending 134464 more bytes", "< location: /y", TossedAway, Ignoring, SettingSize, "< ", LeftIntact },
            lines,
            string.Join(" | ", lines));
    }

    /// <summary>Measured, BL-7440 Notes: the body is still held for <c>100 Continue</c>, and curl has read nothing of it to rewind.</summary>
    [TestMethod]
    [DataRow(2000, new[] { "* close instead of sending 2000 more bytes", StopSending, AbortUpload, Ignoring, SettingSize }, DisplayName = "2000 bytes")]
    [DataRow(1999, new[] { StopSending, AbortUpload, Ignoring }, DisplayName = "1999 bytes")]
    public async Task ExecuteAsync_ChallengeDuringTheContinueWait_StopsTheUploadBeforeItIsRead(int bodyLength, string[] expected)
    {
        string[] lines = await LinesOfTheFirstResponseAsync(bodyLength, "401", Challenge, waitsForContinue: true);

        CollectionAssert.AreEqual(
            (string[])["< www-authenticate: Digest realm=\"r\"", .. expected, "< ", LeftIntact],
            lines,
            string.Join(" | ", lines));
    }

    /// <summary>Gives the lines from the first response's status line, without it, to the one that leaves the connection intact.</summary>
    private static async Task<string[]> LinesOfTheFirstResponseAsync(int bodyLength, string status, HeaderField field, bool waitsForContinue = false)
    {
        RecordingTransferEvents events = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://h/x"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("u", "p"),
            Events = events,
            Http = new HttpRequestOptions
            {
                Version = HttpVersionPreference.Http2PriorKnowledge,
                AuthSchemes = HttpAuthSchemes.Any,
                FollowRedirects = true,
                Body = new BytesBody(new byte[bodyLength], "a/b"),
                Headers = [waitsForContinue ? "Expect: 100-continue" : "Expect:"],
            },
            TimeProvider = new FakeTimeProvider(DateTimeOffset.UnixEpoch),
        };

        await using SessionHoldingConnection connection = new(new AnsweringPeer(status, field) { AnswersAtOnce = waitsForContinue });
        await new HttpProtocolHandler(QueueConnector.For(connection, connection), new ScriptedAuthenticator(null, "Digest x"), null, HttpAuthSchemes.Any)
            .ExecuteAsync(context).AsTask().WaitAsync(TimeSpan.FromSeconds(30));

        string[] lines = [.. events.Events.Select(line => line.TrimEnd('\r', '\n')).SkipWhile(line => !line.StartsWith($"< HTTP/2 {status}", StringComparison.Ordinal)).Skip(1)];
        return lines[..(Array.IndexOf(lines, LeftIntact) + 1)];
    }

    /// <summary>
    /// An HTTP/2 server that answers the first stream once its window is used up, or at once, and the second one at once: with a
    /// status that stops an upload still held for <c>100 Continue</c> when it <see cref="AnswersAtOnce" />.
    /// </summary>
    private sealed class AnsweringPeer : IConnection
    {
        private const int InitialWindow = 65_535;

        private readonly PushedBytesConnection peer = new();

        private readonly HpackEncoder encoder = new();

        private readonly string status;

        private readonly HeaderField field;

        private bool answeredFirst;

        private bool answeredSecond;

        public AnsweringPeer(string status, HeaderField field)
        {
            this.status = status;
            this.field = field;
            Push(Http2FrameFactory.CreateSettings([]));
        }

        /// <summary>Gets a value indicating whether the first stream is answered as soon as its head arrives.</summary>
        public bool AnswersAtOnce { get; init; }

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => peer.ReadAsync(buffer, cancellationToken);

        public async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            await peer.WriteAsync(buffer, cancellationToken);
            if (!answeredFirst && (peer.Written.Length > InitialWindow || (AnswersAtOnce && IsHeadersOfStream(1, buffer.Span))))
            {
                answeredFirst = true;
                Push(Http2FrameFactory.CreateHeaders(1, encoder.Encode([new(":status", status), field]), isEndStream: false, isEndHeaders: true));
                Push(Http2FrameFactory.CreateData(1, "nope"u8.ToArray(), isEndStream: true));
            }

            if (!answeredSecond && IsHeadersOfStream(3, buffer.Span))
            {
                answeredSecond = true;
                Push(Http2FrameFactory.CreateWindowUpdate(0, 1 << 20));
                Push(Http2FrameFactory.CreateWindowUpdate(3, 1 << 20));
                Push(Http2FrameFactory.CreateHeaders(3, encoder.Encode([new(":status", AnswersAtOnce ? "500" : "200")]), isEndStream: true, isEndHeaders: true));
            }
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        private static bool IsHeadersOfStream(byte id, ReadOnlySpan<byte> written) => written.Length > 9 && written[3] == (byte)Http2FrameType.Headers && written[8] == id;

        private void Push(Http2Frame frame) => peer.Push(Http2FrameCodec.Serialize(frame));
    }
}
