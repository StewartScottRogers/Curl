using System.Text;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Testing;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins that <see cref="Http2Session.ConcurrentTransferLimitSettled" /> stays incomplete until the
/// server's first SETTINGS has been read, so a pool lets no waiting <c>-Z</c> transfer open a stream
/// before the server's MAX_CONCURRENT_STREAMS is known: curl 8.18.0 against a server sending
/// MAX_CONCURRENT_STREAMS 8 opens 8 streams on the first connection and a second connection for the
/// rest, where Curl opened 12 on one and hung (STD-274, BL-6234).
/// </summary>
[TestClass]
public sealed class Http2SessionMaxConcurrentStreamsTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ConcurrentTransferLimitSettled_BeforeTheServersSettings_IsIncompleteAndAfterThemComplete()
    {
        HpackEncoder server = new();
        byte[] scripted =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([new Http2Setting(Http2SettingIdentifier.MaxConcurrentStreams, 8)])),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, server.Encode([new(":status", "200")]), isEndStream: true, isEndHeaders: true)),
        ];
        Diagnostics.Arrange("server frames", "SETTINGS MAX_CONCURRENT_STREAMS 8, HEADERS 1 end");
        Diagnostics.Bytes("scripted server bytes", scripted);
        ScriptedConnection connection = new(scripted, 65536);
        Http2Session session = new(connection);
        Http2StreamConnection stream = await StartAsync(session, "/1");
        bool settledBeforeRead = session.ConcurrentTransferLimitSettled.IsCompleted;

        await session.ReceiveAsync(stream, CancellationToken.None);

        Diagnostics.Act("settled before the first read, after it; limit after", string.Join(", ", settledBeforeRead, session.ConcurrentTransferLimitSettled.IsCompleted, session.ConcurrentTransferLimit));
        Diagnostics.Assert("settled after SETTINGS", true, session.ConcurrentTransferLimitSettled.IsCompleted);
        Assert.IsFalse(settledBeforeRead, "a pool must not share the session before the server's SETTINGS");
        Assert.IsTrue(session.ConcurrentTransferLimitSettled.IsCompleted);
        Assert.AreEqual(8, session.ConcurrentTransferLimit);
    }

    [TestMethod]
    public async Task ConcurrentTransferLimitSettled_WhenTheSessionShutsDownBeforeAnySettings_Completes()
    {
        Diagnostics.Arrange("server frames", "none");
        ScriptedConnection connection = new([], 65536);
        Http2Session session = new(connection);
        _ = await StartAsync(session, "/1");

        await session.ShutDownAsync(CancellationToken.None);

        Diagnostics.Act("settled after shutdown", session.ConcurrentTransferLimitSettled.IsCompleted);
        Diagnostics.Assert("settled after shutdown", true, session.ConcurrentTransferLimitSettled.IsCompleted);
        Assert.IsTrue(session.ConcurrentTransferLimitSettled.IsCompleted, "transfers waiting to share a closing session are released");
    }

    private static async Task<Http2StreamConnection> StartAsync(Http2Session session, string path)
    {
        Http2StreamConnection stream = (Http2StreamConnection)session.CreateStream("https", 0, ignoresBody: false);
        await stream.WriteAsync(Encoding.Latin1.GetBytes($"GET {path} HTTP/1.1\r\nHost: h\r\n\r\n"), CancellationToken.None);
        return stream;
    }
}
