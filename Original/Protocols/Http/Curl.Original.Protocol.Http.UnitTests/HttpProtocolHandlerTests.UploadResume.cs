using System.Globalization;
using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// <c>-T</c> with <c>-C</c> over HTTP: the upload resumed from <see cref="ITransferContext.ResumeFrom" />.
/// Every request and message here was measured on curl 8.21.0 against a loopback server that
/// read the whole request, then answered <c>200</c> with an empty body; f.txt holds
/// <c>abcdefghij</c> and the commands are in the BL-332 Notes.
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    private const string ResumeUploadFile = "abcdefghij";

    [TestMethod]
    public async Task ExecuteAsync_FileUploadResumedFromZero_SendsNoContentRange()
    {
        // curl -C 0 -T f.txt http://127.0.0.1:18334/up
        const string expected = "PUT /up HTTP/1.1\r\nHost: 127.0.0.1:18334\r\nUser-Agent: curl/8.24.0\r\nAccept: */*\r\n"
            + "Content-Length: 10\r\n\r\nabcdefghij";
        ScriptedConnection connection = Connection(EmptyOk, 65536, expected);

        TransferResult result = await Handler(QueueConnector.For(connection))
            .ExecuteAsync(ResumedUploadContext("http://127.0.0.1:18334/up", ResumeUploadFileStream(), 0));

        WriteUploadOutcome(result, expected, connection.Written);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    [DataRow(3L, 18332)]
    [DataRow(10L, 18336)]
    [DataRow(20L, 18335)]
    public async Task ExecuteAsync_FileUploadResumedFromAnOffset_FailsWithExit43AndSendsNothing(long resumeFrom, int port)
    {
        // curl 8.23.0 (upstream test33): -C 50 -T file fails with "HTTP upload cannot be resumed".
        ScriptedConnection connection = Connection(EmptyOk, 65536);

        TransferResult result = await Handler(QueueConnector.For(connection))
            .ExecuteAsync(ResumedUploadContext($"http://127.0.0.1:{port}/up", ResumeUploadFileStream(), resumeFrom));

        WriteUploadOutcome(result, string.Empty, connection.Written);
        Assert.AreEqual(CurlExitCode.BadFunctionArgument, result.ExitCode);
        Assert.AreEqual("HTTP upload cannot be resumed", result.ErrorMessage);
        Assert.IsEmpty(connection.Written);
    }

    [TestMethod]
    public async Task ExecuteAsync_StandardInputUploadResumedFromThree_FailsWithExit43AndSendsNothing()
    {
        ScriptedConnection connection = Connection(EmptyOk, 65536);

        TransferResult result = await Handler(QueueConnector.For(connection))
            .ExecuteAsync(ResumedUploadContext("http://127.0.0.1:18337/up", StandardInput(Encoding.Latin1.GetBytes(ResumeUploadFile)), 3));

        WriteUploadOutcome(result, string.Empty, connection.Written);
        Assert.AreEqual(CurlExitCode.BadFunctionArgument, result.ExitCode);
        Assert.IsEmpty(connection.Written);
    }

    [TestMethod]
    [DataRow(null, 18351)]
    [DataRow(3L, 18352)]
    public async Task ExecuteAsync_FileUploadResumedFromAnUnknownOffset_FailsWithExit43AndSendsNothing(long? resumeFrom, int port)
    {
        // curl 8.23.0 (upstream test1041): -C - -T file.
        ScriptedConnection connection = Connection(EmptyOk, 65536);

        TransferResult result = await Handler(QueueConnector.For(connection))
            .ExecuteAsync(UnknownOffsetUploadContext($"http://127.0.0.1:{port}/up", ResumeUploadFileStream(), resumeFrom));

        WriteUploadOutcome(result, string.Empty, connection.Written);
        Assert.AreEqual(CurlExitCode.BadFunctionArgument, result.ExitCode);
        Assert.AreEqual("HTTP upload cannot be resumed", result.ErrorMessage);
        Assert.IsEmpty(connection.Written);
    }

    [TestMethod]
    [DataRow(5L, 18361)]
    [DataRow(-1L, 18362)]
    public async Task ExecuteAsync_BodyPostResumedFromAnOffset_FailsWithExit43AndSendsNothing(long resumeFrom, int port)
    {
        // curl 8.23.0 (upstream test2270): a POST, form or MIME post with a resume offset fails in http_resume.
        ScriptedConnection connection = Connection(EmptyOk, 65536);
        TransferContext context = new()
        {
            Http = new HttpRequestOptions { Body = new BytesBody("field=value"u8.ToArray(), "application/x-www-form-urlencoded") },
            Url = CurlUrl.Parse($"http://127.0.0.1:{port}/post"),
            Output = new MemoryStream(),
            ResumeFrom = resumeFrom,
            TimeProvider = TimeProvider.System,
        };

        TransferResult result = await Handler(QueueConnector.For(connection)).ExecuteAsync(context);

        WriteUploadOutcome(result, string.Empty, connection.Written);
        Assert.AreEqual(CurlExitCode.BadFunctionArgument, result.ExitCode);
        Assert.AreEqual("HTTP upload cannot be resumed", result.ErrorMessage);
        Assert.IsEmpty(connection.Written);
    }

    [TestMethod]
    public async Task ExecuteAsync_BodyPostResumedFromZero_SendsThePost()
    {
        ScriptedConnection connection = Connection(EmptyOk, 65536);
        TransferContext context = new()
        {
            Http = new HttpRequestOptions { Body = new BytesBody("field=value"u8.ToArray(), "application/x-www-form-urlencoded") },
            Url = CurlUrl.Parse("http://127.0.0.1:18363/post"),
            Output = new MemoryStream(),
            ResumeFrom = 0,
            TimeProvider = TimeProvider.System,
        };

        TransferResult result = await Handler(QueueConnector.For(connection)).ExecuteAsync(context);

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        StringAssert.StartsWith(Latin1(connection.Written), "POST /post HTTP/1.1\r\n");
    }

    [TestMethod]
    public async Task ExecuteAsync_VerboseResumedFileUpload_SaysTheRefusalAndLeavesTheConnectionIntact()
    {
        // curl 8.24.0 -v -C 3 -T file (BL-7675).
        RecordingTransferEvents events = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:18364/up"),
            Output = new MemoryStream(),
            Upload = ResumeUploadFileStream(),
            ResumeFrom = 3,
            Events = events,
            TimeProvider = TimeProvider.System,
        };

        await Handler(QueueConnector.For(Connection(EmptyOk, 65536))).ExecuteAsync(context);

        CollectionAssert.IsSubsetOf(
            new[] { "HTTP upload cannot be resumed", "Connection #0 to host 127.0.0.1:18364 left intact" },
            events.Info);
    }

    private static MemoryStream ResumeUploadFileStream() => new(Encoding.Latin1.GetBytes(ResumeUploadFile));

    private TransferContext ResumedUploadContext(string url, Stream upload, long resumeFrom, TimeProvider? time = null, HttpRequestOptions? http = null)
    {
        Diagnostics.Arrange("upload", $"{(upload.CanSeek ? $"{upload.Length}-byte file" : "standard input")}, resumed from {resumeFrom}");
        Diagnostics.Arrange("extra headers", http is null ? "(none)" : string.Join(" | ", http.Headers));
        return new()
        {
            Http = http,
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            Upload = upload,
            ResumeFrom = resumeFrom,
            TimeProvider = time ?? TimeProvider.System,
        };
    }

    private TransferContext UnknownOffsetUploadContext(string url, Stream upload, long? resumeFrom, TimeProvider? time = null)
    {
        Diagnostics.Arrange("upload", $"{(upload.CanSeek ? $"{upload.Length}-byte file" : "standard input")}, -C -, -o offset {resumeFrom?.ToString(CultureInfo.InvariantCulture) ?? "(none)"}");
        return new()
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            Upload = upload,
            ResumeFrom = resumeFrom,
            ResumeUploadFromUnknownOffset = true,
            TimeProvider = time ?? TimeProvider.System,
        };
    }

    /// <summary>Writes the ACT line for the transfer and the ASSERT line for the bytes written to the connection.</summary>
    private void WriteUploadOutcome(TransferResult result, string expectedWritten, byte[] written)
    {
        WriteResult(result);
        Diagnostics.Assert("written", OneLine(expectedWritten), OneLine(Latin1(written)));
    }
}
