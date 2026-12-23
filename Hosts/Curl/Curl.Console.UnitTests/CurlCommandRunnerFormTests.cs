using System.Text;
using Curl.Core;
using Curl.Core.FileSystem;
using Curl.Core.Multipart;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins <c>-F</c> / <c>--form</c> end to end through the production HTTP handler over a
/// <see cref="ScriptedConnector" />, with an injected boundary and an in-memory file. The
/// expected request was measured on 2026-09-26 with curl 8.21.0 (mingw, Schannel) as
/// <c>curl --no-progress-meter -u u:p -F a=b -F f=@&lt;dir&gt;\srv.py http://127.0.0.1:18233/</c>,
/// <c>srv.py</c> holding <c>print(1)</c> LF, through <c>Record-CurlExchange.ps1</c> (BL-233 Notes).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerFormTests
{
    private const string Url = "http://127.0.0.1:18233/";

    private const string Boundary = "------------------------26sLGDDRgOYwegSEyKubav";

    private const string MeasuredRequest =
        "POST / HTTP/1.1\r\n"
        + "Host: 127.0.0.1:18233\r\n"
        + "Authorization: Basic dTpw\r\n"
        + "User-Agent: curl/8.24.0\r\n"
        + "Accept: */*\r\n"
        + "Content-Length: 313\r\n"
        + "Content-Type: multipart/form-data; boundary=" + Boundary + "\r\n"
        + "\r\n"
        + "--" + Boundary + "\r\n"
        + "Content-Disposition: form-data; name=\"a\"\r\n"
        + "\r\n"
        + "b\r\n"
        + "--" + Boundary + "\r\n"
        + "Content-Disposition: form-data; name=\"f\"; filename=\"srv.py\"\r\n"
        + "Content-Type: application/octet-stream\r\n"
        + "\r\n"
        + "print(1)\n\r\n"
        + "--" + Boundary + "--\r\n";

    private const string RedirectBoundary = "------------------------ugfPuRE0XGGB3ODF3hLOBy";

    private const string MeasuredRedirectBody =
        "--" + RedirectBoundary + "\r\n"
        + "Content-Disposition: form-data; name=\"a\"\r\n"
        + "\r\n"
        + "b\r\n"
        + "--" + RedirectBoundary + "\r\n"
        + "Content-Disposition: form-data; name=\"f\"; filename=\"file.txt\"\r\n"
        + "Content-Type: text/plain\r\n"
        + "\r\n"
        + "hello\r\n"
        + "--" + RedirectBoundary + "--\r\n";

    private readonly InMemoryFileSystem files = new();

    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    private readonly ScriptedConnector server = new([Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 5\r\n\r\nhello")]);

    public CurlCommandRunnerFormTests() =>
        files.ExistingContent["srv.py"] = Encoding.ASCII.GetBytes("print(1)\n");

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task RunAsync_FormTextAndFileUpload_SendsTheMeasuredMultipartRequest()
    {
        int exitCode = await RunAsync("-sS", "-u", "u:p", "-F", "a=b", "-F", "f=@srv.py", Url);

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Diff("request", MeasuredRequest, Encoding.Latin1.GetString(server.Written));
        Diagnostics.Assert("stdout", "hello", Encoding.Latin1.GetString(standardOutput.ToArray()));
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(MeasuredRequest, Encoding.Latin1.GetString(server.Written));
        Assert.AreEqual("hello", Encoding.Latin1.GetString(standardOutput.ToArray()));
    }

    /// <summary>
    /// Measured on 2026-09-29 with curl 8.21.0 (mingw, Schannel) as <c>curl -F 'a"b=1' [--form-escape]</c>
    /// (BL-625 Notes): the name's quote goes as <c>%22</c>, or as <c>\"</c> under <c>--form-escape</c>.
    /// </summary>
    [TestMethod]
    [DataRow(false, "name=\"a%22b\"")]
    [DataRow(true, "name=\"a\\\"b\"")]
    public async Task RunAsync_FormEscape_EscapesThePartNameAsCurlDoes(bool formEscape, string sentName)
    {
        string[] arguments = formEscape ? ["-sS", "--form-escape", "-F", "a\"b=1", Url] : ["-sS", "-F", "a\"b=1", Url];

        int exitCode = await RunAsync(arguments);

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("request has the escaped part name", true, Encoding.Latin1.GetString(server.Written).Contains($"Content-Disposition: form-data; {sentName}\r\n", StringComparison.Ordinal));
        Assert.AreEqual(0, exitCode);
        Assert.Contains($"Content-Disposition: form-data; {sentName}\r\n", Encoding.Latin1.GetString(server.Written));
    }

    /// <summary>
    /// Measured on 2026-10-10 with curl 8.21.0 (Schannel) as <c>curl -F name=daniel -H '&lt;header&gt;'</c>
    /// (upstream tests 277 and 669, BL-1972): the parts are <c>form-data</c> only while the
    /// <c>-H</c> type is <c>multipart/form-data</c>; any other type, an empty one included, makes
    /// them <c>attachment</c>.
    /// </summary>
    [TestMethod]
    [DataRow("Content-Type: text/info", "text/info", "attachment", DisplayName = "upstream test277")]
    [DataRow("Content-type: multipart/form-data; charset=utf-8", "multipart/form-data; charset=utf-8", "form-data", DisplayName = "upstream test669")]
    [DataRow("content-type: Multipart/Form-Data", "Multipart/Form-Data", "form-data", DisplayName = "any case")]
    [DataRow("Content-Type:", "", "attachment", DisplayName = "empty")]
    [DataRow("Content-Type;", "", "attachment", DisplayName = "empty, sent")]
    public async Task RunAsync_FormWithCustomContentType_SendsTheMeasuredTypeAndDisposition(string header, string sentType, string disposition)
    {
        int exitCode = await RunAsync("-sS", "-H", "A: b", "-H", "X-Content-Type: no", "-H", "Content-Typo: no", "-H", header, "-H", "Content-Type: second", "-F", "name=daniel", Url);

        string expectedBody =
            "--" + Boundary + "\r\n"
            + $"Content-Disposition: {disposition}; name=\"name\"\r\n"
            + "\r\n"
            + "daniel\r\n"
            + "--" + Boundary + "--\r\n";
        string expectedEnd = $"Content-Length: {expectedBody.Length}\r\nContent-Type: {sentType}; boundary={Boundary}\r\n\r\n{expectedBody}";
        string written = Encoding.Latin1.GetString(server.Written);
        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("request ends", expectedEnd, written[^Math.Min(written.Length, expectedEnd.Length)..]);
        Assert.AreEqual(0, exitCode);
        Assert.EndsWith(expectedEnd, written);
    }

    [TestMethod]
    public async Task RunAsync_FormWithOutputFile_SendsTheMultipartRequestAndWritesTheFile()
    {
        int exitCode = await RunAsync("-sS", "-u", "u:p", "-F", "a=b", "-F", "f=@srv.py", "-o", "out.txt", Url);

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Diff("request", MeasuredRequest, Encoding.Latin1.GetString(server.Written));
        Diagnostics.Assert("out.txt", "hello", Encoding.Latin1.GetString(files.Written["out.txt"].ToArray()));
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(MeasuredRequest, Encoding.Latin1.GetString(server.Written));
        Assert.AreEqual("hello", Encoding.Latin1.GetString(files.Written["out.txt"].ToArray()));
    }

    [TestMethod]
    public async Task RunAsync_FormFileThatCannotBeOpened_Exits26WithoutConnecting()
    {
        files.UnreadablePaths.Add("nope.txt");
        Diagnostics.Arrange("unreadable path", "nope.txt");

        int exitCode = await RunAsync("-F", "a=b", "-F", "f=@nope.txt", Url);

        Diagnostics.Assert("exit code", 26, exitCode);
        Diagnostics.Assert(
            "stderr",
            $"curl: (26) {MultipartFormBodyBuilder.OpenFailedMessage}\n",
            Lf(Encoding.UTF8.GetString(standardError.ToArray())));
        Diagnostics.Assert("requests sent", 0, server.Targets.Count);
        Assert.AreEqual(26, exitCode);
        Assert.AreEqual(
            $"curl: (26) {MultipartFormBodyBuilder.OpenFailedMessage}{Environment.NewLine}",
            Encoding.UTF8.GetString(standardError.ToArray()));
        Assert.IsEmpty(server.Targets);
    }

    [TestMethod]
    public async Task RunAsync_FormFile_ClosesTheFileAfterTheTransfer()
    {
        TrackingFileSystem tracking = new();
        Diagnostics.Arrange("command line", "curl -sS -F \"f=<x\" " + Url);

        int exitCode;
        using (Diagnostics.Phase("run"))
        {
            exitCode = await new CurlCommandRunner(
                    _ => new TransferDispatch(new ProtocolDispatcher(
                        EngineComposition.CreateProtocolHandlers(server, new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"), new PassThroughTlsProvider(), new LoopbackDnsResolver()))),
                    files,
                    files,
                    standardOutput,
                    standardError,
                    new MemoryStream(),
                    runsOnWindows: false,
                    formBodyBuilder: new MultipartFormBodyBuilder(tracking, Encoding.UTF8, () => Boundary))
                .RunAsync(["-sS", "-F", "f=<x", Url]);
        }

        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Act("files opened", tracking.Opened.Count);
        Diagnostics.Assert("opened stream still readable", false, tracking.Opened.Single().CanRead);
        Assert.IsFalse(tracking.Opened.Single().CanRead);
    }

    /// <summary>
    /// Measured on 2026-09-27 with curl 8.21.0 (mingw, Schannel) as
    /// <c>curl -L --max-redirs 1 -F a=b -F f=@&lt;dir&gt;\file.txt http://127.0.0.1:18298/first</c>,
    /// <c>file.txt</c> holding <c>hello</c>, answered 307 or 308 with <c>Location: /next</c>
    /// (BL-298 Notes): both POSTs carry the same body, boundary and all.
    /// </summary>
    [TestMethod]
    [DataRow(307)]
    [DataRow(308)]
    public async Task RunAsync_FormFollowed307Or308_SendsTheMeasuredMultipartBodyOnBothRequests(int status)
    {
        files.ExistingContent["file.txt"] = Encoding.ASCII.GetBytes("hello");
        ScriptedConnector redirectingServer = new(
        [
            Encoding.Latin1.GetBytes($"HTTP/1.1 {status} Moved\r\nLocation: /next\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"),
            Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 5\r\nConnection: close\r\n\r\nhello"),
        ]);

        Diagnostics.Arrange("redirect status", status);
        Diagnostics.Arrange("command line", "curl -sS -L -F a=b -F f=@file.txt http://127.0.0.1:18298/first");

        int exitCode;
        using (Diagnostics.Phase("run"))
        {
            exitCode = await new CurlCommandRunner(
                    _ => new TransferDispatch(new ProtocolDispatcher(
                        EngineComposition.CreateProtocolHandlers(redirectingServer, new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"), new PassThroughTlsProvider(), new LoopbackDnsResolver()))),
                    files,
                    files,
                    standardOutput,
                    standardError,
                    new MemoryStream(),
                    runsOnWindows: false,
                    formBodyBuilder: new MultipartFormBodyBuilder(files, Encoding.UTF8, () => RedirectBoundary))
                .RunAsync(["-sS", "-L", "-F", "a=b", "-F", "f=@file.txt", "http://127.0.0.1:18298/first"]);
        }

        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Bytes("requests", redirectingServer.Written);
        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Diff(
            "requests",
            MeasuredRedirectRequest("/first") + MeasuredRedirectRequest("/next"),
            Encoding.Latin1.GetString(redirectingServer.Written));
        Diagnostics.Assert("stdout", "hello", Encoding.Latin1.GetString(standardOutput.ToArray()));
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(
            MeasuredRedirectRequest("/first") + MeasuredRedirectRequest("/next"),
            Encoding.Latin1.GetString(redirectingServer.Written));
        Assert.AreEqual("hello", Encoding.Latin1.GetString(standardOutput.ToArray()));
    }

    /// <summary>
    /// The part curl 8.21.0 sent on 2026-09-26 for <c>-F "t=hi;encoder=base64"</c>
    /// (<c>MultipartFormBodyBuilderEncoderTests</c>, 187 bytes), under this class's boundary.
    /// </summary>
    [TestMethod]
    public async Task RunAsync_FormBase64Encoder_SendsTheBase64EncodedPart()
    {
        int exitCode = await RunAsync("-sS", "-F", "t=hi;encoder=base64", Url);

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("request declares its length", true, Encoding.Latin1.GetString(server.Written).Contains("Content-Length: 187\r\n", StringComparison.Ordinal));
        Diagnostics.Assert("request has base64 part", true, Encoding.Latin1.GetString(server.Written).Contains("Content-Transfer-Encoding: base64\r\n\r\naGk=\r\n", StringComparison.Ordinal));
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(
            "POST / HTTP/1.1\r\n"
            + "Host: 127.0.0.1:18233\r\n"
            + "User-Agent: curl/8.24.0\r\n"
            + "Accept: */*\r\n"
            + "Content-Length: 187\r\n"
            + "Content-Type: multipart/form-data; boundary=" + Boundary + "\r\n"
            + "\r\n"
            + "--" + Boundary + "\r\n"
            + "Content-Disposition: form-data; name=\"t\"\r\n"
            + "Content-Transfer-Encoding: base64\r\n"
            + "\r\n"
            + "aGk=\r\n"
            + "--" + Boundary + "--\r\n",
            Encoding.Latin1.GetString(server.Written));
    }

    /// <summary>Measured with curl 8.24.0 (STD-590, BL-7058): the transfer is never performed, so it has no scheme, number or connection.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task RunAsync_FormUnknownEncoder_WritesOutAsATransferNeverPerformed(bool parallel)
    {
        string[] arguments = ["-s", "-o", "out.txt", "-e", "http://r/", "-w", "[%{scheme}][%{conn_id}][%{xfer_id}][%{referer}][%{method}][%{filename_effective}]", "-F", "t=hi;encoder=bogus", Url];

        int exitCode = await RunAsync(parallel ? ["-Z", .. arguments] : arguments);

        Assert.AreEqual(43, exitCode);
        Assert.AreEqual("[][-1][-1][][GET][out.txt]", Encoding.UTF8.GetString(standardOutput.ToArray()));
    }

    /// <summary>Measured on 2026-09-27 with curl 8.21.0 (mingw, Schannel): <c>curl -sS -F "t=hi;encoder=bogus" http://127.0.0.1:1/</c>.</summary>
    [TestMethod]
    public async Task RunAsync_FormUnknownEncoder_Exits43WithoutConnecting()
    {
        int exitCode = await RunAsync("-sS", "-F", "t=hi;encoder=bogus", Url);

        Diagnostics.Assert("exit code", 43, exitCode);
        Diagnostics.Assert(
            "stderr",
            "curl: (43) A libcurl function was given a bad argument\n",
            Lf(Encoding.UTF8.GetString(standardError.ToArray())));
        Diagnostics.Assert("requests sent", 0, server.Targets.Count);
        Assert.AreEqual(43, exitCode);
        Assert.AreEqual(
            $"curl: (43) A libcurl function was given a bad argument{Environment.NewLine}",
            Encoding.UTF8.GetString(standardError.ToArray()));
        Assert.IsEmpty(server.Targets);
    }

    /// <summary>
    /// The body BL-275 pinned from curl 8.21.0 for <c>printf 'hello\nworld' | curl -F a=@- URL</c>
    /// (<c>MultipartFormBodyBuilderStandardInputTests</c>, 173 bytes), built by the runner's own
    /// builder, with its random 46-character boundary, from the standard input the runner is given.
    /// </summary>
    [TestMethod]
    public async Task RunAsync_FormUploadFromStandardInput_SendsStandardInputAsAPartNamedDash()
    {
        int exitCode = await RunWithStandardInputAsync(server, "-sS", "-F", "a=@-", Url);

        string written = Encoding.Latin1.GetString(server.Written);
        string boundary = SentBoundary(written);
        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("boundary length", 46, boundary.Length);
        Diagnostics.Diff(
            "request",
            "POST / HTTP/1.1\r\n"
            + "Host: 127.0.0.1:18233\r\n"
            + "User-Agent: curl/8.24.0\r\n"
            + "Accept: */*\r\n"
            + "Content-Length: 173\r\n"
            + "Content-Type: multipart/form-data; boundary=" + boundary + "\r\n"
            + "\r\n"
            + "--" + boundary + "\r\n"
            + "Content-Disposition: form-data; name=\"a\"; filename=\"-\"\r\n"
            + "\r\n"
            + "hello\nworld\r\n"
            + "--" + boundary + "--\r\n",
            written);
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(46, boundary.Length);
        Assert.AreEqual(
            "POST / HTTP/1.1\r\n"
            + "Host: 127.0.0.1:18233\r\n"
            + "User-Agent: curl/8.24.0\r\n"
            + "Accept: */*\r\n"
            + "Content-Length: 173\r\n"
            + "Content-Type: multipart/form-data; boundary=" + boundary + "\r\n"
            + "\r\n"
            + "--" + boundary + "\r\n"
            + "Content-Disposition: form-data; name=\"a\"; filename=\"-\"\r\n"
            + "\r\n"
            + "hello\nworld\r\n"
            + "--" + boundary + "--\r\n",
            written);
    }

    /// <summary>
    /// curl 8.21.0 sends piped standard input to the first URL of <c>-F "a=&lt;-" URL1 URL2</c>
    /// and nothing to the second, which it declares with the first body's length and fails
    /// with exit 26 before sending (BL-311 Context; ADR-0958, which amends ADR-0062).
    /// </summary>
    [TestMethod]
    public async Task RunAsync_FormContentFromStandardInputOnTwoUrls_SendsTheInputOnceThenFailsTheSecond()
    {
        ScriptedConnector twoResponses = new(
        [
            Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"),
            Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"),
        ]);

        int exitCode = await RunWithStandardInputAsync(twoResponses, "-sS", "-F", "a=<-", Url, Url);

        string written = Encoding.Latin1.GetString(twoResponses.Written);
        Diagnostics.Assert("exit code", 26, exitCode);
        Diagnostics.Diff(
            "request tail",
            "Content-Length: 159\r\n" + FormBody(SentBoundary(written), "hello\nworld"),
            written[written.IndexOf("Content-Length", StringComparison.Ordinal)..]);
        Assert.AreEqual(26, exitCode);
        Assert.AreEqual(
            "Content-Length: 159\r\n" + FormBody(SentBoundary(written), "hello\nworld"),
            written[written.IndexOf("Content-Length", StringComparison.Ordinal)..]);
    }

    private static string FormBody(string boundary, string content) =>
        "Content-Type: multipart/form-data; boundary=" + boundary + "\r\n"
        + "\r\n"
        + "--" + boundary + "\r\nContent-Disposition: form-data; name=\"a\"\r\n\r\n"
        + content
        + "\r\n--" + boundary + "--\r\n";

    private static string SentBoundary(string written) =>
        written.Split("boundary=")[1].Split("\r\n")[0];

    private static string Lf(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);

    private async Task<int> RunWithStandardInputAsync(ScriptedConnector connector, params string[] arguments)
    {
        Diagnostics.Arrange("command line", "curl " + string.Join(" ", arguments));
        Diagnostics.Arrange("standard input", "hello\nworld");

        int exitCode;
        using (Diagnostics.Phase("run"))
        {
            exitCode = await new CurlCommandRunner(
                    _ => new TransferDispatch(new ProtocolDispatcher(
                        EngineComposition.CreateProtocolHandlers(connector, new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"), new PassThroughTlsProvider(), new LoopbackDnsResolver()))),
                    files,
                    files,
                    standardOutput,
                    standardError,
                    new MemoryStream(Encoding.ASCII.GetBytes("hello\nworld")),
                    runsOnWindows: false)
                .RunAsync(arguments);
        }

        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Bytes("requests", connector.Written);

        return exitCode;
    }

    private static string MeasuredRedirectRequest(string path) =>
        $"POST {path} HTTP/1.1\r\n"
        + "Host: 127.0.0.1:18298\r\n"
        + "User-Agent: curl/8.24.0\r\n"
        + "Accept: */*\r\n"
        + "Content-Length: 297\r\n"
        + "Content-Type: multipart/form-data; boundary=" + RedirectBoundary + "\r\n"
        + "\r\n"
        + MeasuredRedirectBody;

    private async Task<int> RunAsync(params string[] arguments)
    {
        Diagnostics.Arrange("command line", "curl " + string.Join(" ", arguments));

        int exitCode;
        using (Diagnostics.Phase("run"))
        {
            exitCode = await new CurlCommandRunner(
                    _ => new TransferDispatch(new ProtocolDispatcher(
                        EngineComposition.CreateProtocolHandlers(server, new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"), new PassThroughTlsProvider(), new LoopbackDnsResolver()))),
                    files,
                    files,
                    standardOutput,
                    standardError,
                    new MemoryStream(),
                    runsOnWindows: false,
                    formBodyBuilder: new MultipartFormBodyBuilder(files, Encoding.UTF8, () => Boundary))
                .RunAsync(arguments);
        }

        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Bytes("request", server.Written);

        return exitCode;
    }

    /// <summary>Opens every path as <c>xy</c> and keeps each stream it opened.</summary>
    private sealed class TrackingFileSystem : IFileSystem
    {
        public List<Stream> Opened { get; } = [];

        public ValueTask<FileOpenResult> OpenForReadAsync(string path, CancellationToken cancellationToken)
        {
            MemoryStream stream = new("xy"u8.ToArray(), writable: false);
            Opened.Add(stream);

            return ValueTask.FromResult(FileOpenResult.Opened(stream, stream.Length, null));
        }

        public ValueTask<FileOpenResult> OpenForWriteAsync(
            string path,
            FileWriteMode mode,
            UnixFileMode createMode,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
