using System.Text;
using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// BL-6895 (fitness STD-478): a <c>1xx</c> head other than <c>101</c> before the upgrade's reply is read
/// past. Measured with Record-CurlExchange.ps1 against curl 8.24.0 (curlimages/curl, Linux), 2026-12-18:
/// <c>103 Early Hints</c> then <c>101</c> prints <c>101</c> with both heads in <c>-D</c> and <c>-v</c>,
/// <c>%{size_header}</c> 169 (both heads) and <c>%{num_headers}</c> 3 (the <c>101</c>'s lines only);
/// <c>100</c> then <c>200</c> fails with 22 <c>Refused WebSocket upgrade: 200</c> after both heads.
/// </summary>
[TestClass]
public sealed class WsInterimHeadTests
{
    private const string Head103 = "HTTP/1.1 103 Early Hints\r\nLink: </a>\r\n\r\n";
    private const string Head100 = "HTTP/1.1 100 Continue\r\n\r\n";
    private const string Head101 =
        "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: s3pPLMBiTxaQ9kYGzzhZRbK+xOo=\r\n\r\n";
    private const string Head200 = "HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n";

    [TestMethod]
    public async Task ReadAsync_103Then101InOneRead_ReturnsThe101AndKeepsTheInterimHead()
    {
        byte[] frame = [0x81, 0x01, 0x61];

        WsUpgradeResponse response = await WsUpgradeResponseReader.ReadAsync(new ScriptedConnection([.. Bytes(Head103 + Head101), .. frame]), new(), CancellationToken.None);

        Assert.AreEqual(101, response.StatusCode);
        CollectionAssert.AreEqual(Bytes(Head101), response.Head);
        CollectionAssert.AreEqual(Bytes(Head103), response.InterimHeads);
        CollectionAssert.AreEqual(frame, response.Remaining);
    }

    [TestMethod]
    public async Task ReadAsync_100Then102Then101InSeparateReads_SkipsBothInterimHeads()
    {
        WsUpgradeResponse response = await WsUpgradeResponseReader.ReadAsync(
            new ScriptedConnection(Bytes(Head100), Bytes("HTTP/1.1 102 Processing\r\n\r\n"), Bytes(Head101)),
            new(),
            CancellationToken.None);

        Assert.AreEqual(101, response.StatusCode);
        CollectionAssert.AreEqual(Bytes(Head100 + "HTTP/1.1 102 Processing\r\n\r\n"), response.InterimHeads);
    }

    [TestMethod]
    public async Task ReadAsync_NoInterimHead_HasNoInterimHeads()
    {
        WsUpgradeResponse response = await WsUpgradeResponseReader.ReadAsync(new ScriptedConnection(Bytes(Head101)), new(), CancellationToken.None);

        Assert.IsEmpty(response.InterimHeads);
    }

    [TestMethod]
    public async Task ReadAsync_InterimHeadWithAHeaderWithoutAColon_FailsWith8()
    {
        WsTransferException failure = await Assert.ThrowsExactlyAsync<WsTransferException>(
            async () => await WsUpgradeResponseReader.ReadAsync(new ScriptedConnection(Bytes("HTTP/1.1 103 X\r\nodd\r\n\r\n" + Head101)), new(), CancellationToken.None));

        Assert.AreEqual(CurlExitCode.WeirdServerReply, failure.ExitCode);
        Assert.AreEqual(WsHeaderLines.HeaderWithoutColon, failure.Message);
    }

    [TestMethod]
    public async Task ReadAsync_BytesAfterAnInterimHeadThatCannotBeAHead_FailsWith8AsAnInvalidStatusLine()
    {
        WsTransferException failure = await Assert.ThrowsExactlyAsync<WsTransferException>(
            async () => await WsUpgradeResponseReader.ReadAsync(new ScriptedConnection(Bytes(Head103 + "garbage")), new(), CancellationToken.None));

        Assert.AreEqual(CurlExitCode.WeirdServerReply, failure.ExitCode);
        Assert.AreEqual("Invalid status line", failure.Message);
    }

    [TestMethod]
    public async Task ExecuteAsync_103Then101_AcceptsTheUpgradeAndWritesBothHeads()
    {
        Run run = await RunAsync(Head103 + Head101 + "\x88\x02\x03\xe8");

        Assert.AreEqual(CurlExitCode.Ok, run.Result.ExitCode);
        Assert.AreEqual(Head103 + Head101, run.HeaderOutput);
        Assert.AreEqual(101, run.Result.Report!.ResponseCode);
        Assert.AreEqual(169L, run.Result.Report.HeaderSize);
        Assert.AreEqual(3, run.Result.Report.PseudoHeaders.Count);
        CollectionAssert.AreEqual(
            new[] { "< HTTP/1.1 103 Early Hints\r\n", "< Link: </a>\r\n", "< \r\n", "< HTTP/1.1 101 Switching Protocols\r\n" },
            run.Events.Transcript.Where(line => line.StartsWith("< ", StringComparison.Ordinal)).Take(4).ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_100Then200_RefusesWithTheFinalStatusAfterBothHeads()
    {
        Run run = await RunAsync(Head100 + Head200);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, run.Result.ExitCode);
        Assert.AreEqual("Refused WebSocket upgrade: 200", run.Result.ErrorMessage);
        Assert.AreEqual(Head100 + Head200, run.HeaderOutput);
        Assert.AreEqual(200, run.Result.Report!.ResponseCode);
        Assert.AreEqual(1, run.Result.Report.PseudoHeaders.Count);
    }

    private static byte[] Bytes(string text) => Encoding.Latin1.GetBytes(text);

    private static async Task<Run> RunAsync(string reply)
    {
        var events = new RecordingTransferEvents();
        var headerOutput = new MemoryStream();
        var handler = new WsProtocolHandler(
            new RecordingConnector(ConnectResult.Connected(new ScriptedConnection(Bytes(reply)), null, connectionNumber: 0)),
            new RecordingAuthenticator(),
            new FixedRandomSource());
        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("ws://127.0.0.1:47933/a"),
            Output = new MemoryStream(),
            HeaderOutput = headerOutput,
            Events = events,
        });
        return new Run(result, events, Encoding.Latin1.GetString(headerOutput.ToArray()));
    }

    private sealed record Run(TransferResult Result, RecordingTransferEvents Events, string HeaderOutput);
}
