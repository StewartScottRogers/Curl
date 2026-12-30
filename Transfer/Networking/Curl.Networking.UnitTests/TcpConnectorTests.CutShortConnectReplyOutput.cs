using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins a CONNECT reply whose lines the <c>-D</c> or <c>-i</c> output does not take. curl 8.24.0, measured on Windows and
/// Linux (BL-7619): a failing <c>-D</c> ends it with exit 23 as the status line arrives, whether the rest of the reply
/// opens the tunnel, refuses it or never comes; and a pipe nobody reads holds curl until somebody does (BL-7613).
/// </summary>
public sealed partial class TcpConnectorTests
{
    private const string StatusLine = "HTTP/1.1 200 OK\r\n";
    // A line is taken once the next has started, so this leaves the status line and "A: 1" taken.
    private const string CutReply = StatusLine + "A: 1\r\nB";

    [TestMethod]
    [DataRow(StatusLine, "A: 1\r\n\r\n", 17, DisplayName = "a complete reply")]
    [DataRow("HTTP/1.1 403 Forbidden\r\n", "A: 1\r\n\r\n", 24, DisplayName = "a refused reply")]
    [DataRow(StatusLine, "A: 1", 17, DisplayName = "a stalled reply")]
    public async Task ConnectAsync_WhenTheStatusLineCannotBeWrittenOut_EndsWithExit23ThereAndTakesNoOtherLine(string statusLine, string rest, int length)
    {
        var events = new HeadRecordingTransferEvents { Write = () => ValueTask.FromException(new IOException("The pipe is being closed.")) };
        var proxyConnection = new ScriptedConnection(Encoding.Latin1.GetBytes(statusLine + rest)) { ExceptionAfterScript = new OperationCanceledException() };
        var connector = CreateProxyConnector(proxyConnection, new FakeTlsProvider());

        var result = await connector.ConnectAsync(PlainTarget with { Events = events }, CancellationToken.None);

        Assert.AreEqual((CurlExitCode.WriteError, $"client returned ERROR on write of {length} bytes"), (result.ExitCode, result.ErrorMessage));
        Assert.AreEqual((0, 0L), (result.ConnectReplyHeadersStored, result.ProxyConnectHeaderBytes));
        CollectionAssert.AreEqual(new[] { statusLine }, events.Heads);
        CollectionAssert.AreEqual(new[] { statusLine }, events.ResponseHeaderLines, "curl's -v still shows the line it could not write");
        Assert.IsTrue(proxyConnection.IsDisposed);
    }

    [TestMethod]
    [DataRow("HTTP/1.1 200 OK\r\n", "", 0, DisplayName = "the status line alone")]
    [DataRow("HTTP/1.1 200 OK\r\n ", "", 0, DisplayName = "a continuation of the status line begun")]
    [DataRow("HTTP/1.1 200 OK\r\nA: 1", "HTTP/1.1 200 OK\r\n", 0, DisplayName = "inside a header line")]
    [DataRow("HTTP/1.1 200 OK\r\nA: 1\r\n", "HTTP/1.1 200 OK\r\n", 0, DisplayName = "after a whole line")]
    [DataRow("HTTP/1.1 200 OK\r\nA: 1\r\nB: 2\r\n", "HTTP/1.1 200 OK\r\nA: 1\r\n", 1, DisplayName = "before the blank line")]
    [DataRow("HTTP/1.1 200 OK\r\nA: 1\r\n\r", "HTTP/1.1 200 OK\r\nA: 1\r\n", 1, DisplayName = "inside the blank line")]
    [DataRow("HTTP/1.1 200 OK\r\nA: 1\r\n ", "HTTP/1.1 200 OK\r\n", 0, DisplayName = "a continuation begun")]
    [DataRow("HTTP/1.1 200 OK\r\nA: 1\r\n b\r\n", "HTTP/1.1 200 OK\r\n", 0, DisplayName = "after a continuation")]
    public async Task ConnectAsync_WhenTheReplyStallsUntilCancelled_WritesAndCountsTheLinesCurlHasTaken(string sent, string taken, int headerCount)
    {
        var events = new HeadRecordingTransferEvents();
        var proxyConnection = new ScriptedConnection(Encoding.Latin1.GetBytes(sent)) { ExceptionAfterScript = new OperationCanceledException() };
        var connector = CreateProxyConnector(proxyConnection, new FakeTlsProvider());

        var canceled = await Assert.ThrowsAsync<OperationCanceledException>(async () => await connector.ConnectAsync(PlainTarget with { Events = events }, CancellationToken.None));

        var carried = ConnectResult.CarriedBy(canceled)!;
        Assert.AreEqual(taken, string.Concat(events.Heads));
        Assert.AreEqual((headerCount, (long)taken.Length), (carried.ConnectReplyHeadersStored, carried.ProxyConnectHeaderBytes));
        Assert.AreEqual(taken.Length == 0 ? 0 : 200, carried.ProxyConnectResponseCode);
    }

    [TestMethod]
    public async Task ConnectAsync_WhenAnOutputSaysHowManyBytesItTook_WordsTheFailureAsAShortWrite()
    {
        var events = new HeadRecordingTransferEvents { Write = () => ValueTask.FromException(new OutputWriteFailedException(0, "No space left on device")) };
        var connector = CreateProxyConnector(new ScriptedConnection(Encoding.Latin1.GetBytes(StatusLine + "\r\n")), new FakeTlsProvider());

        var result = await connector.ConnectAsync(PlainTarget with { Events = events }, CancellationToken.None);

        Assert.AreEqual((CurlExitCode.WriteError, "Failure writing output to destination, passed 17 returned 0"), (result.ExitCode, result.ErrorMessage));
    }


    [TestMethod]
    public async Task ConnectAsync_WhenALaterLineCannotBeWrittenOut_EndsWithExit23()
    {
        var writes = 0;
        var events = new HeadRecordingTransferEvents { Write = () => ++writes == 1 ? ValueTask.CompletedTask : ValueTask.FromException(new IOException("The pipe is being closed.")) };
        var proxyConnection = new ScriptedConnection(Encoding.Latin1.GetBytes(StatusLine + "A: 1\r\n\r\n"));
        var connector = CreateProxyConnector(proxyConnection, new FakeTlsProvider());

        var result = await connector.ConnectAsync(PlainTarget with { Events = events }, CancellationToken.None);

        Assert.AreEqual((CurlExitCode.WriteError, "client returned ERROR on write of 8 bytes"), (result.ExitCode, result.ErrorMessage));
        CollectionAssert.AreEqual(new[] { StatusLine, "A: 1\r\n\r\n" }, events.Heads);
    }

    [TestMethod]
    public async Task ConnectAsync_WhenTheRestOfACutReplyCannotBeWrittenOut_KeepsTheCancellationAndDisposesTheConnection()
    {
        var writes = 0;
        var events = new HeadRecordingTransferEvents { Write = () => ++writes == 1 ? ValueTask.CompletedTask : ValueTask.FromException(new IOException("The pipe is being closed.")) };
        var proxyConnection = new ScriptedConnection(Encoding.Latin1.GetBytes(CutReply)) { ExceptionAfterScript = new OperationCanceledException() };
        var connector = CreateProxyConnector(proxyConnection, new FakeTlsProvider());

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await connector.ConnectAsync(PlainTarget with { Events = events }, CancellationToken.None));

        CollectionAssert.AreEqual(new[] { StatusLine, "A: 1\r\n" }, events.Heads);
        Assert.IsTrue(proxyConnection.IsDisposed);
    }

    [TestMethod]
    public async Task ConnectAsync_WhenNobodyTakesTheStatusLine_EndsOnceItIsTakenAndDisposesTheConnection()
    {
        var taken = new TaskCompletionSource();
        var events = new HeadRecordingTransferEvents { Write = () => new ValueTask(taken.Task) };
        var proxyConnection = new ScriptedConnection(Encoding.Latin1.GetBytes(CutReply)) { ExceptionAfterScript = new OperationCanceledException() };
        var connector = CreateProxyConnector(proxyConnection, new FakeTlsProvider());

        var connect = connector.ConnectAsync(PlainTarget with { Events = events }, CancellationToken.None).AsTask();

        Assert.IsFalse(connect.IsCompleted);
        taken.SetResult();
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await connect.WaitAsync(TimeSpan.FromSeconds(30)));
        Assert.IsTrue(proxyConnection.IsDisposed);
    }
}
