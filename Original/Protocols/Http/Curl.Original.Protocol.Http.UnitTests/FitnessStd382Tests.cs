using System.Net;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins fitness finding STD-382 on <see cref="HttpProtocolHandler" /> (BL-6569, ADR-1579):
/// <c>--anyauth -T -</c> whose stdin was already read when the 401 came. Where curl's seek of stdin
/// fails (a pipe off Windows, <see cref="IRewindableUpload.CanRewind" /> false) the retry fails
/// before it connects with exit 65 <c>seek callback returned error 2</c>, as curl 8.23.0 on Linux
/// does; where it succeeds (Windows, even on a pipe) the retry goes on from where stdin is, which
/// is its end, so the authorised request carries an empty chunked body: <c>[200 1 5 0]</c> as
/// System32 curl 8.23.0 prints.
/// </summary>
[TestClass]
public sealed class FitnessStd382Tests
{
    private const string Url = "http://127.0.0.1:29081/x";

    private const string Challenge = "HTTP/1.1 401 Unauthorized\r\nWWW-Authenticate: Basic realm=\"x\"\r\nContent-Length: 0\r\n\r\n";

    private const string Ok = "HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ExecuteAsync_AnyAuth401AfterAStdinUploadThatCannotBeRewoundWasRead_FailsWithExit65AndTheSeekMessage()
    {
        UnrewindableStream stdin = new("hello"u8.ToArray());
        TurnTakingConnection challenged = new(65536, Challenge);
        QueueConnector connector = QueueConnector.For(challenged);
        RecordingTransferEvents events = new();

        TransferResult result = await RunAsync(stdin, connector, events);

        Diagnostics.Assert("exit, message, connects, stdin read", $"SendFailRewind, {HttpTransferMessages.UploadSeekFailed}, 1, True", $"{result.ExitCode}, {result.ErrorMessage}, {connector.Targets.Count}, {stdin.HasBeenRead}");
        Assert.AreEqual(CurlExitCode.SendFailRewind, result.ExitCode);
        Assert.AreEqual(HttpTransferMessages.UploadSeekFailed, result.ErrorMessage);
        Assert.AreEqual(401, result.Report!.ResponseCode);
        Assert.HasCount(1, connector.Targets);
        Assert.IsTrue(stdin.HasBeenRead);
    }

    [TestMethod]
    public async Task ExecuteAsync_AnyAuth401AfterAStdinUploadThatCurlCouldRewindWasRead_RetriesWithCredentialsOnTheKeptConnectionFromWhereItIs()
    {
        SeekableLookingStdin stdin = new("hello"u8.ToArray());
        TurnTakingConnection kept = new(65536, Challenge, Ok);
        QueueConnector connector = QueueConnector.For(kept);
        RecordingTransferEvents events = new();

        TransferResult result = await RunAsync(stdin, connector, events);

        Diagnostics.Assert("exit, code, connects", "Ok, 200, 1", $"{result.ExitCode}, {result.Report?.ResponseCode}, {connector.Targets.Count}");
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(200, result.Report!.ResponseCode);
        Assert.HasCount(1, connector.Targets);
        StringAssert.Contains(kept.Written, "Authorization: Basic dTpw");
        StringAssert.EndsWith(kept.Written, "\r\n\r\n0\r\n\r\n");
    }

    private async Task<TransferResult> RunAsync(Stream stdin, QueueConnector connector, RecordingTransferEvents events)
    {
        TransferContext context = new()
        {
            Url = CurlUrl.Parse(Url),
            Output = new MemoryStream(),
            Upload = stdin,
            Credentials = new NetworkCredential("u", "p"),
            Http = new HttpRequestOptions { AuthSchemes = HttpAuthSchemes.Any, Headers = ["Expect:"] },
            Events = events,
        };
        Diagnostics.Arrange("upload", "5-byte stdin, already read when the 401 comes");

        TransferResult result = await new HttpProtocolHandler(connector, new ScriptedAuthenticator(null, "Basic dTpw"), null, HttpAuthSchemes.Any).ExecuteAsync(context);

        Diagnostics.Act("exit code, response code, connects", $"{result.ExitCode}, {result.Report?.ResponseCode}, {connector.Targets.Count}");
        return result;
    }

    /// <summary>Stdin that cannot seek but whose seek curl could make succeed, as on Windows.</summary>
    private sealed class SeekableLookingStdin(byte[] content) : MemoryStream(content), IRewindableUpload
    {
        public override bool CanSeek => false;

        public bool CanRewind => true;
    }
}
