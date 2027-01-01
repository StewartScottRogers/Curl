using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins BL-7705 (Surly fitness finding STD-652): curl 8.24.0 off Windows sends an upload under
/// <c>-B</c> as it does under <c>--crlf</c>, chunked and with a carriage return put before each bare
/// line feed; on Windows <c>-B</c> leaves an HTTP upload as it is.
/// </summary>
[TestClass]
public sealed class UseAsciiUploadLineEndingTests
{
    private const string Head = "PUT /u HTTP/1.1\r\nHost: 127.0.0.1:21612\r\nUser-Agent: curl/8.24.0\r\nAccept: */*\r\n";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(true, false, true, Head + "Transfer-Encoding: chunked\r\n\r\n3\r\nq\r\n\r\n0\r\n\r\n")]
    [DataRow(true, false, false, Head + "Content-Length: 2\r\n\r\nq\n")]
    [DataRow(false, true, false, Head + "Transfer-Encoding: chunked\r\n\r\n3\r\nq\r\n\r\n0\r\n\r\n")]
    [DataRow(false, false, true, Head + "Content-Length: 2\r\n\r\nq\n")]
    public async Task ExecuteAsync_Upload_ConvertsLineEndingsForCrlfAndForUseAsciiOnlyOffWindows(bool useAscii, bool crlf, bool convertsAsciiUploads, string expectedSent)
    {
        ScriptedConnection connection = new(Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n"), 65536);
        HttpProtocolHandler handler = new(QueueConnector.For(connection), new SilentAuthenticator()) { ConvertsAsciiUploads = convertsAsciiUploads };
        Diagnostics.Arrange("-B, --crlf, converts for -B", string.Join(", ", useAscii, crlf, convertsAsciiUploads));

        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("http://127.0.0.1:21612/u"),
            Output = new MemoryStream(),
            Upload = new MemoryStream("q\n"u8.ToArray()),
            UseAscii = useAscii,
            ConvertLineEndings = crlf,
            Http = new HttpRequestOptions { UserAgent = "curl/8.24.0" },
        });

        string sent = Encoding.Latin1.GetString(connection.Written);
        Diagnostics.Act("exit code, request", string.Join(", ", result.ExitCode, sent));
        Diagnostics.Assert("request", expectedSent, sent);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(expectedSent, sent);
    }
}
