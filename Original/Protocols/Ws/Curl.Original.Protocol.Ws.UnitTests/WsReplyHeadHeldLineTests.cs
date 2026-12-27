using System.Text;
using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Pins how a <c>ws</c> reply head holds a colon-less header line until the bytes after it say whether it is continued,
/// as curl 8.24.0 does (measured with its official Windows build through <c>Record-CurlExchange.ps1</c>, BL-7401).
/// </summary>
[TestClass]
public sealed class WsReplyHeadHeldLineTests
{
    private const string Status101 = "HTTP/1.1 101 X\r\n";

    private const string Status200 = "HTTP/1.1 200 OK\r\n";

    private const string Interim = "HTTP/1.1 103 E\r\n";

    [TestMethod]
    [DataRow(Status200 + "bad\r\n", Status200, "bad\r\n", "Invalid response header")]
    [DataRow(Status101 + "A: 1\r\nbad\r\n", Status101 + "A: 1\r\n", "bad\r\n", "Invalid response header")]
    [DataRow(Interim + "bad\r\n", Interim, "bad\r\n", "Invalid response header")]
    [DataRow(Status200 + "bad", Status200, "bad", null)]
    [DataRow(Status200 + "bad\r\n ", Status200, "bad", null)]
    [DataRow(Status200 + "A: 1\r\n ", Status200 + "A: 1\r\n", null, null)]
    public async Task ExecuteAsync_CancelledWhileALineIsHeld_HandsItToTheEngineAndLeavesItOutOfTheHead(string reply, string written, string? held, string? info)
    {
        using var cancellation = new CancellationTokenSource();
        var connection = new CancelledAfterReplyConnection(Encoding.Latin1.GetBytes(reply), cancellation);
        var handler = new WsProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection, null)), new RecordingAuthenticator(), new FixedRandomSource());
        var headerOutput = new MemoryStream();
        var context = new TransferContext { Url = CurlUrl.Parse("ws://h/"), Output = new MemoryStream(), HeaderOutput = headerOutput, CancellationToken = cancellation.Token };

        OperationCanceledException cancelled = await Assert.ThrowsAsync<OperationCanceledException>(async () => await handler.ExecuteAsync(context));

        byte[]? heldBytes = (byte[]?)cancelled.Data["Curl.Engine.HeadBytesHeldAtTimeout"];
        Assert.AreEqual(held, heldBytes is null ? null : Encoding.Latin1.GetString(heldBytes));
        Assert.AreEqual(info, (string?)cancelled.Data["Curl.Engine.HeadInfoLineAtTimeout"]);
        Assert.AreEqual(written, Encoding.Latin1.GetString(headerOutput.ToArray()));
    }

    [TestMethod]
    [DataRow(Status101 + "A: 1\r\n b\r\n\r\n", CurlExitCode.GotNothing, null)]
    [DataRow(Status200 + "bad\0\r\n\r\n", CurlExitCode.WeirdServerReply, "NUL byte in header")]
    [DataRow(Status200 + "bad\r\n x:\r\n\r\n", CurlExitCode.WeirdServerReply, "Header without colon")]
    public async Task ExecuteAsync_WholeHead_IsJudgedAsOneWithNoLineHeld(string reply, CurlExitCode exitCode, string? message)
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(reply));
        var handler = new WsProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection, null)), new RecordingAuthenticator(), new FixedRandomSource());

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("ws://h/"), Output = new MemoryStream() });

        Assert.AreEqual(exitCode, result.ExitCode);
        if (message is not null)
        {
            Assert.AreEqual(message, result.ErrorMessage);
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_HeldLineFollowedByAnEndlessContinuation_IsTooLarge()
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(Status200 + "bad\r\n" + new string(' ', 102400)));
        var handler = new WsProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection, null)), new RecordingAuthenticator(), new FixedRandomSource());

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("ws://h/"), Output = new MemoryStream() });

        Assert.AreEqual(CurlExitCode.TooLarge, result.ExitCode);
    }

    [TestMethod]
    [DataRow(Status200 + "bad\r\nZ", Status200)]
    [DataRow(Interim + "bad\r\nZ", Interim)]
    public async Task ExecuteAsync_ColonlessLineFollowedByAByteThatDoesNotContinueIt_IsRefusedAtOnce(string reply, string written)
    {
        using var cancellation = new CancellationTokenSource();
        var connection = new CancelledAfterReplyConnection(Encoding.Latin1.GetBytes(reply), cancellation);
        var handler = new WsProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection, null)), new RecordingAuthenticator(), new FixedRandomSource());
        var headerOutput = new MemoryStream();
        var context = new TransferContext { Url = CurlUrl.Parse("ws://h/"), Output = new MemoryStream(), HeaderOutput = headerOutput, CancellationToken = cancellation.Token };

        TransferResult result = await handler.ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("Header without colon", result.ErrorMessage);
        Assert.AreEqual(written, Encoding.Latin1.GetString(headerOutput.ToArray()));
    }
}
