using System.Text;

using Curl.Networking.Fakes;

namespace Curl.Networking;

/// <summary>
/// Pins a CONNECT reply a time limit cut short whose lines the <c>-D</c> or <c>-i</c> output does not take (BL-7613).
/// curl 8.24.0, measured on Windows: with stdout closed, <c>-i</c> still ends with exit 28, and a pipe nobody reads holds
/// curl until somebody does, then exit 28. A failing <c>-D</c> ends curl with exit 23 as the first line arrives; Curl,
/// which writes a head once it has stopped arriving, ends with 28 there.
/// </summary>
public sealed partial class TcpConnectorTests
{
    private const string CutReply = "HTTP/1.1 200 OK\r\nA: 1\r\n";

    [TestMethod]
    public async Task ConnectAsync_WhenTheCutReplyCannotBeWrittenOut_KeepsTheCancellationAndDisposesTheConnection()
    {
        var events = new HeadRecordingTransferEvents { Write = () => ValueTask.FromException(new IOException("The pipe is being closed.")) };
        var proxyConnection = new ScriptedConnection(Encoding.Latin1.GetBytes(CutReply)) { ExceptionAfterScript = new OperationCanceledException() };
        var connector = CreateProxyConnector(proxyConnection, new FakeTlsProvider());

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await connector.ConnectAsync(PlainTarget with { Events = events }, CancellationToken.None));

        Assert.IsTrue(proxyConnection.IsDisposed);
    }

    [TestMethod]
    public async Task ConnectAsync_WhenNobodyTakesTheCutReply_EndsOnceItIsTakenAndDisposesTheConnection()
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
