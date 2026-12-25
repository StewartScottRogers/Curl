using System.Net;
using System.Text;
using Curl.Original.Protocol.Rtsp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Rtsp;

/// <summary>
/// Pins BL-7109: what curl 8.24.0 (Windows, measured against a scripted server) reports of a reply head that <c>-m</c> cuts
/// off, or that the server cuts off before its status line ends.
/// </summary>
[TestClass]
public sealed class RtspStalledReplyHeadTests
{
    private const string Url = "rtsp://127.0.0.1:47872/x";

    private const string Status = "RTSP/1.0 200 OK\r\n";

    private const string Interim = "RTSP/1.0 199 X\r\nCSeq: 1\r\n\r\n";

    [TestMethod]
    [DataRow(Status, "", 200, 17, DisplayName = "the status line alone")]
    [DataRow(Status + "CSeq: 1\r\n", "CSeq: 1\r\n", 200, 26, DisplayName = "a header line no byte has followed")]
    [DataRow(Status + "CSeq: 1\r\nPub", "Pub", 200, 29, DisplayName = "part of a header line")]
    [DataRow(Status + "CSeq: 1\r\n A: b\r\n", "CSeq: 1 A: b\r\n", 200, 31, DisplayName = "a folded line")]
    [DataRow("RTSP/1.0 2", "RTSP/1.0 2", 0, 10, DisplayName = "part of the status line")]
    [DataRow("RTS", "RTS", 0, 3, DisplayName = "part of RTSP/")]
    [DataRow(Interim, "", 199, 27, DisplayName = "an interim reply alone")]
    [DataRow(Interim + "RTS", "RTS", 199, 30, DisplayName = "part of RTSP/ after an interim reply")]
    [DataRow(Interim + Status, "", 200, 44, DisplayName = "a status line after an interim reply")]
    public async Task ExecuteAsync_HeadStallsUntilCancelled_ReportsTheStatusAndWritesWhatWasHeld(string sent, string held, int status, int headerSize)
    {
        MemoryStream headers = new();

        OperationCanceledException cancelled = await StallAsync(sent, headers, new RecordingTransferEvents());

        TransferReport report = (TransferReport)cancelled.Data["Curl.Engine.TransferReport"]!;
        Assert.AreEqual(status, report.ResponseCode);
        Assert.AreEqual(headerSize, report.HeaderSize);
        Assert.IsGreaterThan(0L, report.RequestSize);
        Assert.AreEqual(headerSize, headers.Length);
        Assert.EndsWith(held, Encoding.Latin1.GetString(headers.ToArray()));
        CollectionAssert.AreEqual(Encoding.Latin1.GetBytes(held), (byte[])cancelled.Data["Curl.Engine.HeadBytesHeldAtTimeout"]!);
    }

    [TestMethod]
    [DataRow(Status, 0, DisplayName = "the status line alone")]
    [DataRow(Status + "CSeq: 1\r\n", 1, DisplayName = "a header line no byte has followed")]
    [DataRow(Status + "CSeq: 1\r\nPub", 1, DisplayName = "part of the next header line")]
    [DataRow(Status + "CSeq: 1\r\nPublic: a\r\n", 2, DisplayName = "a second line no byte has followed")]
    public async Task ExecuteAsync_HeadStallsUntilCancelled_CountsEveryWholeHeaderLine(string sent, int headerLines)
    {
        // curl 8.24.0: RTSP/1.0 200 OK, CSeq: 1, then silence with -m 3 reports %{num_headers} 1 (BL-7140).
        OperationCanceledException cancelled = await StallAsync(sent, new MemoryStream(), new RecordingTransferEvents());

        TransferReport report = (TransferReport)cancelled.Data["Curl.Engine.TransferReport"]!;
        Assert.HasCount(headerLines, report.PseudoHeaders);
    }

    [TestMethod]
    public async Task ExecuteAsync_NothingThatCanBeginAReplyBeforeTheStall_ReportsNoStatusAndNoHeader()
    {
        MemoryStream headers = new();

        OperationCanceledException cancelled = await StallAsync("$\0", headers, new RecordingTransferEvents());

        TransferReport report = (TransferReport)cancelled.Data["Curl.Engine.TransferReport"]!;
        Assert.AreEqual(0, report.ResponseCode);
        Assert.AreEqual(0, report.HeaderSize);
        Assert.AreEqual(0, headers.Length);
    }

    [TestMethod]
    [DataRow("RTS", CurlExitCode.RtspCseqError, 0, 3, DisplayName = "part of RTSP/ is a reply with no CSeq")]
    [DataRow("RTSP", CurlExitCode.RtspCseqError, 0, 4, DisplayName = "RTSP is a reply with no CSeq")]
    [DataRow(Interim + "RTS", CurlExitCode.GotNothing, 199, 30, DisplayName = "part of RTSP/ after an interim reply")]
    [DataRow(Interim + "RTSP/", CurlExitCode.GotNothing, 199, 32, DisplayName = "RTSP/ after an interim reply")]
    [DataRow(Interim + "RTSP/1.0 2", CurlExitCode.GotNothing, 199, 37, DisplayName = "part of a status line after an interim reply")]
    public async Task ExecuteAsync_ServerClosesBeforeTheStatusLineEnds_WritesThePartAndEndsAsCurlDoes(string sent, CurlExitCode exitCode, int status, int headerSize)
    {
        MemoryStream headers = new();
        RecordingTransferEvents events = new();

        TransferResult result = await Handler(new ScriptedConnection(Encoding.Latin1.GetBytes(sent)))
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream(), HeaderOutput = headers, Events = events });

        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual(status, result.Report?.ResponseCode);
        Assert.AreEqual(headerSize, result.Report?.HeaderSize);
        Assert.AreEqual(sent, Encoding.Latin1.GetString(headers.ToArray()));
        Assert.IsTrue(events.Transcript.Any(line => line.StartsWith("< " + sent.Split('\n')[^1], StringComparison.Ordinal)));
    }

    private static async Task<OperationCanceledException> StallAsync(string sent, Stream headers, RecordingTransferEvents events)
    {
        using CancellationTokenSource cancellation = new();
        StallingConnection server = new(Encoding.Latin1.GetBytes(sent), cancellation);
        TransferContext context = new() { Url = CurlUrl.Parse(Url), Output = new MemoryStream(), HeaderOutput = headers, Events = events, CancellationToken = cancellation.Token };

        return await Assert.ThrowsAsync<OperationCanceledException>(async () => await Handler(server).ExecuteAsync(context));
    }

    private static RtspProtocolHandler Handler(IConnection server) =>
        new(new RecordingConnector(ConnectResult.Connected(server)), new RecordingAuthenticator(), null, null, new RtspSessionState());

    /// <summary>Takes the request, sends <c>sent</c> in one read, then cancels the transfer on the next, as <c>-m</c> passing does.</summary>
    private sealed class StallingConnection(byte[] sent, CancellationTokenSource cancellation) : IConnection
    {
        private bool read;

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (!read)
            {
                read = true;
                sent.CopyTo(buffer);
                return sent.Length;
            }

            await cancellation.CancelAsync();
            cancellationToken.ThrowIfCancellationRequested();
            return 0;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
