using System.Text;
using Curl.Extended.Protocol.Syslog.Client;
using Curl.Extended.Protocol.Syslog.UnitTests.Transport;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.UnitTests.Client;

/// <summary>
/// What a transfer tells the progress meter and <c>--trace</c> (EXT-322), how <c>--url-query</c>'s <c>+</c> reads
/// (EXT-325), and that standard input a retry finds already read is not sent in part (EXT-321).
/// </summary>
[TestClass]
public sealed class SyslogSendReportingTests
{
    private const string Url = "syslog://collector/?host=web1&time=2026-12-25T10:00:00Z";

    private static ValueTask<TransferResult> ExecuteAsync(FakeSyslogNetwork network, ITransferContext context, string transport) =>
        new SyslogProtocolHandler(new(network, network, null!, null!), () => "box").ExecuteAsync(new SyslogContext(context, transport));

    [TestMethod]
    [DataRow("tcp", "46 <13>1 2026-12-25T10:00:00Z web1 curl - - - one")]
    [DataRow("udp", "<13>1 2026-12-25T10:00:00Z web1 curl - - - one")]
    public async Task ExecuteAsync_Upload_ReportsEachMessageSentAndTheBytesUploaded(string transport, string first)
    {
        Reports reports = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse(Url),
            Output = new MemoryStream(),
            Upload = new MemoryStream("one\ntwo\n"u8.ToArray()),
            Events = reports,
            Progress = reports,
        };

        TransferResult result = await ExecuteAsync(new(), context, transport);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.HasCount(2, reports.Sent);
        Assert.AreEqual(first, reports.Sent[0]);
        CollectionAssert.AreEqual(new (long, long?)[] { (4, 8), (8, 8) }, reports.Uploaded);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadOfUnknownLength_ReportsNoTotal()
    {
        Reports reports = new();
        TransferContext context = new() { Url = CurlUrl.Parse(Url), Output = new MemoryStream(), Upload = new Unsized("one\n"u8.ToArray()), Progress = reports };

        await ExecuteAsync(new(), context, "tcp");

        CollectionAssert.AreEqual(new (long, long?)[] { (4, null) }, reports.Uploaded);
    }

    [TestMethod]
    public async Task ExecuteAsync_PostData_ReportsItsLength()
    {
        Reports reports = new();
        TransferContext context = new() { Url = CurlUrl.Parse(Url), Output = new MemoryStream(), PostData = "hello"u8.ToArray(), Progress = reports };

        await ExecuteAsync(new(), context, "tcp");

        CollectionAssert.AreEqual(new (long, long?)[] { (5, 5) }, reports.Uploaded);
    }

    [TestMethod]
    public async Task ExecuteAsync_PlusInAQueryValue_IsASpaceExceptInTime()
    {
        FakeSyslogNetwork network = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("syslog://collector/?host=web1&time=2026-12-25T10:00:00+01:00&sd=%5Ba@1+k=%22a%2Bb+c%22%5D"),
            Output = new MemoryStream(),
            PostData = "x"u8.ToArray(),
        };

        TransferResult result = await ExecuteAsync(network, context, "udp");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual("<13>1 2026-12-25T10:00:00+01:00 web1 curl - - [a@1 k=\"a+b c\"] x", network.Datagrams[0]);
    }

    [TestMethod]
    public async Task ExecuteAsync_PlusInAnAppName_IsRefusedAsASpace()
    {
        TransferContext context = new() { Url = CurlUrl.Parse("syslog://collector/?app=my+app"), Output = new MemoryStream(), PostData = "x"u8.ToArray() };

        TransferResult result = await ExecuteAsync(new(), context, "udp");

        Assert.AreEqual(CurlExitCode.UrlMalformat, result.ExitCode, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadAlreadyReadWithNoWayBack_EndsWithExit65AndSendsNothing()
    {
        FakeSyslogNetwork network = new();
        TransferContext context = new() { Url = CurlUrl.Parse(Url), Output = new MemoryStream(), Upload = new ReadAlready() };

        TransferResult result = await ExecuteAsync(network, context, "tcp");

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.SendFailRewind, "Cannot resend the upload: seek callback returned error 2"), result);
        Assert.IsEmpty(network.Actions);
    }

    [TestMethod]
    [DataRow(null, CurlExitCode.Ok, 1)]
    [DataRow("seek callback returned error 2", CurlExitCode.SendFailRewind, 0)]
    public async Task ExecuteAsync_UploadAlreadyReadThatCanRewind_IsSentFromItsStartOrNotAtAll(string? failure, CurlExitCode expected, int datagrams)
    {
        FakeSyslogNetwork network = new();
        Rewinder upload = new("one\n"u8.ToArray(), failure);
        upload.Position = 2;
        TransferContext context = new() { Url = CurlUrl.Parse(Url), Output = new MemoryStream(), Upload = upload };

        TransferResult result = await ExecuteAsync(network, context, "udp");

        Assert.AreEqual(expected, result.ExitCode, result.ErrorMessage);
        Assert.HasCount(datagrams, network.Datagrams);
        Assert.IsTrue(datagrams == 0 || network.Datagrams[0].EndsWith(" one", StringComparison.Ordinal), string.Join('|', network.Datagrams));
    }

    [TestMethod]
    public async Task ExecuteAsync_RewindableUploadsNotReadYet_AreSentAsTheyAre()
    {
        foreach (Stream upload in new Stream[] { new Unread("one\n"u8.ToArray()), new UnreadRewinder("one\n"u8.ToArray()) })
        {
            FakeSyslogNetwork network = new();
            TransferContext context = new() { Url = CurlUrl.Parse(Url), Output = new MemoryStream(), Upload = upload };

            TransferResult result = await ExecuteAsync(network, context, "udp");

            Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
            Assert.HasCount(1, network.Datagrams);
        }
    }

    private sealed class Unread(byte[] content) : MemoryStream(content), IRewindableUpload
    {
        public bool CanRewind => true;
    }

    private sealed class UnreadRewinder(byte[] content) : MemoryStream(content), IUploadRewinder
    {
        public bool HasBeenRead => false;

        public string? RewindToStart() => throw new InvalidOperationException("rewound");
    }

    private sealed class Rewinder(byte[] content, string? failure) : MemoryStream(content), IUploadRewinder
    {
        public bool HasBeenRead => true;

        public string? RewindToStart()
        {
            Position = 0;
            return failure;
        }
    }

    private sealed class Unsized(byte[] content) : MemoryStream(content)
    {
        public override bool CanSeek => false;
    }

    private sealed class ReadAlready : MemoryStream, IRewindableUpload
    {
        // As standard input is on Windows: it claims it can seek a pipe it cannot.
        public bool CanRewind => true;

        public bool HasBeenRead => true;
    }

    private sealed class Reports : ITransferEvents, ITransferProgress
    {
        public List<string> Sent { get; } = [];

        public List<(long, long?)> Uploaded { get; } = [];

        public void ReportDataSent(ReadOnlySpan<byte> bytes) => Sent.Add(Encoding.UTF8.GetString(bytes));

        public void ReportUploaded(long bytesSoFar, long? expectedTotal) => Uploaded.Add((bytesSoFar, expectedTotal));

        public void ReportTransferStarted()
        {
        }

        public void ReportDownloaded(long bytesSoFar, long? expectedTotal)
        {
        }

        public void ReportInfo(string text)
        {
        }

        public void ReportConnectionOpened(ConnectionOpenedEvent opened)
        {
        }

        public void ReportConnectionReused(ConnectionReusedEvent reused)
        {
        }

        public void ReportTlsHandshake(TlsHandshakeEvent handshake)
        {
        }

        public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent)
        {
        }

        public void ReportRequestHeader(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportResponseHeader(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportDataReceived(ReadOnlySpan<byte> bytes)
        {
        }
    }
}
