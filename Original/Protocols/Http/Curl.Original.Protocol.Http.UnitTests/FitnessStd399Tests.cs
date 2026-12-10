using System.Net;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins fitness finding STD-399 on <see cref="HttpProtocolHandler" /> (BL-6631, ADR-1579):
/// an <c>--anyauth -T -</c> upload whose stdin was read and cannot be rewound (a pipe off Windows)
/// fails exit 65 at the 401, and the resend it never made still counts as one follow, so
/// <c>%{num_redirects}</c> is 1, as curl 8.23.0 on Linux prints (<c>[401 1 65]</c>).
/// </summary>
[TestClass]
public sealed class FitnessStd399Tests
{
    private const string Url = "http://127.0.0.1:29081/x";

    private const string Challenge = "HTTP/1.1 401 Unauthorized\r\nWWW-Authenticate: Basic realm=\"x\"\r\nContent-Length: 0\r\n\r\n";

    private const string Ok = "HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ExecuteAsync_AnyAuth401AfterAStdinUploadThatCannotBeRewoundWasRead_CountsTheFailedResendAsOneFollow()
    {
        UnrewindableStream stdin = new("hello"u8.ToArray());
        TurnTakingConnection challenged = new(65536, Challenge);
        QueueConnector connector = QueueConnector.For(challenged);
        RecordingTransferEvents events = new();

        TransferResult result = await RunAsync(stdin, connector, events);

        Diagnostics.Assert("exit, code, redirects", "SendFailRewind, 401, 1", $"{result.ExitCode}, {result.Report?.ResponseCode}, {result.Report?.RedirectCount}");
        Assert.AreEqual(CurlExitCode.SendFailRewind, result.ExitCode);
        Assert.AreEqual(401, result.Report!.ResponseCode);
        Assert.AreEqual(1, result.Report.RedirectCount);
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
}
