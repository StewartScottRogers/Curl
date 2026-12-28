using Curl.Http2;
using Curl.Http3;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins BL-7430: a final 2xx an HTTP/3 stream has received counts as the answer to the wait for <c>100 Continue</c>
/// before the wait's own read of the status line has run, so a send that fails in between still delivers it.
/// </summary>
[TestClass]
public sealed class Http3ContinueWaitFinal2xxTests
{
    [TestMethod]
    [DataRow("200", true)]
    [DataRow("500", false)]
    [DataRow("103", false)]
    public async Task AnsweredWithFinal2xx_TheStreamHasTakenTheHeadAndTheEndingWriteLosesTheConnection_FollowsTheStatus(string status, bool expected)
    {
        TimeSpan neverArrives = TimeSpan.FromSeconds(30);
        PushedBytesConnection server = new();
        FakeMultiplexedStream request = new(0, []) { Incoming = server, WritesBeforeHold = 1 };
        await using Http3Session session = new(new FakeMultiplexedConnection(request));
        Http3StreamConnection stream = new(session, "https", null, false, null, HttpFrameLog.Silent, new Http3StreamTrace(new RecordingTransferEvents()));
        using HttpContinueWaitConnection waiting = new(stream) { ContinueWait = TimeSpan.FromSeconds(1), IsMultiplexedStream = true, Http3Stream = stream };
        await waiting.WriteAsync("PUT /x HTTP/3\r\nHost: h\r\n\r\n"u8.ToArray(), CancellationToken.None);

        // Flow control holds the body up, so the body's write is what takes the head.
        Task written = waiting.WriteAsync(new byte[1000], CancellationToken.None).AsTask();
        await request.WriteHeld.WaitAsync(neverArrives);
        server.Push(new Http3HeadersFrame(new QpackEncoder(0, 0).EncodeFieldSection(0, [new HeaderField(":status", status)])).ToBytes());
        await server.DrainedAsync().WaitAsync(neverArrives);
        request.ReleaseHeldWrites();
        await written.WaitAsync(neverArrives);

        // A body of unknown length ends with a write of its own, and the connection has idled out by then.
        request.WriteException = new MultiplexedConnectionFailedException(CurlExitCode.SendError, "idle");
        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(async () => await stream.EndRequestAsync(CancellationToken.None));

        Assert.AreEqual(CurlExitCode.SendError, failure.ExitCode);
        Assert.AreEqual(expected, waiting.AnsweredWithFinal2xx);
    }
}
