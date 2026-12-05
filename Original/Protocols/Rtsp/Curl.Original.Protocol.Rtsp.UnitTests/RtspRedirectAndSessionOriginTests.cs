using System.Text;
using Curl.Original.Protocol.Rtsp.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Rtsp;

/// <summary>
/// Pins what upstream test3233 needs of RTSP in curl 8.23.0: a reply's <c>Location</c> is the redirect target a
/// followed redirect goes to, and a session ID learned from one origin is not sent to another unless
/// <c>CURLOPT_UNRESTRICTED_AUTH</c> allows it.
/// </summary>
[TestClass]
public sealed class RtspRedirectAndSessionOriginTests
{
    private const string FirstUrl = "rtsp://127.0.0.1:47950/media";

    private const string OtherUrl = "rtsp://example.com:47950/media";

    private static RtspReplyHead HeadOf(params (string Name, string Value)[] headers) =>
        new(302, 1, 0, 0, null, []) { HeaderLines = [.. headers.Select(header => new KeyValuePair<string, string>(header.Name, header.Value))] };

    [TestMethod]
    [DataRow("rtsp://example.com:47950/3233", "rtsp://example.com:47950/3233")]
    [DataRow("/other", "rtsp://127.0.0.1:47950/other")]
    [DataRow("sibling", "rtsp://127.0.0.1:47950/sibling")]
    public void Find_LocationHeader_IsTheRedirectTargetResolvedAgainstTheRequestUrl(string location, string expected)
    {
        string? target = RtspRedirectLocation.Find(CurlUrl.Parse(FirstUrl), HeadOf(("Server", "x"), ("location", location)));

        Assert.AreEqual(expected, target);
    }

    /// <remarks>
    /// Off Windows <c>Uri.TryCreate("/x", UriKind.Absolute, ...)</c> succeeds as <c>file:///x</c>, so a check that
    /// asked <c>Uri</c> whether the value is absolute kept these values unresolved there (BL-6297).
    /// </remarks>
    [TestMethod]
    [DataRow("/a/b?c=1", "rtsp://127.0.0.1:47950/a/b?c=1")]
    [DataRow("/with:colon", "rtsp://127.0.0.1:47950/with:colon")]
    [DataRow(":nothing", "rtsp://127.0.0.1:47950/:nothing")]
    [DataRow("//other.example:554/x", "rtsp://other.example:554/x")]
    public void Find_PathOrNetworkPathLocation_IsResolvedAgainstTheRequestUrlOnEveryPlatform(string location, string expected)
    {
        Assert.AreEqual(expected, RtspRedirectLocation.Find(CurlUrl.Parse(FirstUrl), HeadOf(("Location", location))));
    }

    [TestMethod]
    public void Find_EmptyLocationBeforeAFilledOne_TakesTheFilledOne()
    {
        string? target = RtspRedirectLocation.Find(CurlUrl.Parse(FirstUrl), HeadOf(("Location", string.Empty), ("Location", "rtsp://a/b")));

        Assert.AreEqual("rtsp://a/b", target);
    }

    [TestMethod]
    public void Find_NoLocationOrOnlyEmptyOnes_IsNull()
    {
        Assert.IsNull(RtspRedirectLocation.Find(CurlUrl.Parse(FirstUrl), HeadOf(("Server", "x"))));
        Assert.IsNull(RtspRedirectLocation.Find(CurlUrl.Parse(FirstUrl), HeadOf(("Location", string.Empty))));
    }

    [TestMethod]
    public void Find_RelativeLocationThatCannotBeResolved_IsNull()
    {
        Assert.IsNull(RtspRedirectLocation.Find(CurlUrl.Parse(FirstUrl), HeadOf(("Location", "//["))));
    }

    [TestMethod]
    public async Task ExecuteAsync_ReplyWithALocation_ReportsItAsTheRedirectUrl()
    {
        var server = new ScriptedConnection(Bytes("RTSP/1.0 302 Found\r\nCSeq: 1\r\nLocation: rtsp://example.com:47950/3233\r\n\r\n"));

        TransferResult result = await Handler(server).ExecuteAsync(Context(FirstUrl));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(302, result.Report?.ResponseCode);
        Assert.AreEqual("rtsp://example.com:47950/3233", result.Report?.RedirectUrl);
    }

    [TestMethod]
    public async Task ExecuteAsync_ReplyWithoutALocation_ReportsNoRedirectUrl()
    {
        var server = new ScriptedConnection(Bytes("RTSP/1.0 200 OK\r\nCSeq: 1\r\n\r\n"));

        TransferResult result = await Handler(server).ExecuteAsync(Context(FirstUrl));

        Assert.IsNull(result.Report?.RedirectUrl);
    }

    [TestMethod]
    [DataRow(OtherUrl, false, false)]
    [DataRow(OtherUrl, true, true)]
    [DataRow(FirstUrl, false, true)]
    public async Task ExecuteAsync_SessionIdLearnedFromOneOrigin_IsSentToAnotherOnlyWhenCredentialsMayGoThere(string secondUrl, bool trusted, bool sendsSession)
    {
        var state = new RtspSessionState();
        var first = new ScriptedConnection(Bytes("RTSP/1.0 302 Found\r\nCSeq: 1\r\nSession: SHOULD-NOT-LEAK\r\nLocation: rtsp://example.com:47950/3233\r\n\r\n"));
        var second = new ScriptedConnection(Bytes("RTSP/1.0 200 OK\r\nCSeq: 2\r\n\r\n"));

        _ = await Handler(first, state).ExecuteAsync(Context(FirstUrl));
        TransferResult result = await Handler(second, state).ExecuteAsync(Context(secondUrl, new HttpRequestOptions { SendsCredentialsToOtherOrigins = trusted }));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(sendsSession, Encoding.Latin1.GetString(second.Sent).Contains("Session: SHOULD-NOT-LEAK\r\n", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task ExecuteAsync_SessionIdTheCallerSet_IsSentToEveryOrigin()
    {
        var settings = new RtspRequestSettings { Kind = RtspRequestKind.Options, StreamUri = FirstUrl, SessionId = "mine" };
        var server = new ScriptedConnection(Bytes("RTSP/1.0 200 OK\r\nCSeq: 1\r\n\r\n"));

        _ = await new RtspProtocolHandler(new RecordingConnector(ConnectResult.Connected(server)), new RecordingAuthenticator(), null, settings, new RtspSessionState()).ExecuteAsync(Context(OtherUrl));

        StringAssert.Contains(Encoding.Latin1.GetString(server.Sent), "Session: mine\r\n");
    }

    [TestMethod]
    public void SessionIdToSend_ByWhereTheIdWasLearnedAndWhereTheRequestGoes()
    {
        var state = new RtspSessionState { RequestOrigin = "rtsp://a:1" };
        state.AcceptSession("id ");

        state.RequestOrigin = "rtsp://a:1";
        Assert.AreEqual("id", state.SessionIdToSend(allowsOtherOrigins: false));
        state.RequestOrigin = "rtsp://b:1";
        Assert.IsNull(state.SessionIdToSend(allowsOtherOrigins: false));
        Assert.AreEqual("id", state.SessionIdToSend(allowsOtherOrigins: true));
        state.ForgetSessionId();
        Assert.IsNull(state.SessionIdToSend(allowsOtherOrigins: false));
    }

    private static byte[] Bytes(string text) => Encoding.Latin1.GetBytes(text);

    private static RtspProtocolHandler Handler(IConnection connection, RtspSessionState? state = null) =>
        new(new RecordingConnector(ConnectResult.Connected(connection)), new RecordingAuthenticator(), null, new RtspRequestSettings { Kind = RtspRequestKind.Options, StreamUri = FirstUrl }, state ?? new RtspSessionState());

    private static TransferContext Context(string url, HttpRequestOptions? http = null) =>
        new() { Url = CurlUrl.Parse(url), Output = new MemoryStream(), Http = http };
}
