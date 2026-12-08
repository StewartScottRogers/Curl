using Curl.Extension.WebSocketRepl.Session;
using Curl.WebSocket;

namespace Curl.Extension.WebSocketRepl;

/// <summary>EXT-176: a connection that ends inside a frame fails the <c>--ws-repl</c> session (RFC 6455 section 5.2, ADR-1037).</summary>
[TestClass]
public sealed class FitnessExt176Tests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(new byte[] { 0x82, 0x7E, 0x03, 0xE8, 1, 2, 3 }, DisplayName = "payload cut short")]
    [DataRow(new byte[] { 0x82 }, DisplayName = "head cut short")]
    public async Task RunAsync_ConnectionEndsInsideAFrame_ReportsTheIncompleteFrame(byte[] received)
    {
        ScriptedConnection connection = new((0, received));
        using WebSocketReplSession session = new(connection, new FixedRandomSource([1, 2, 3, 4]));

        using WebSocketReplLineReader lines = new(new StringReader(string.Empty));
        WebSocketReplOutcome outcome = await session.RunAsync(
            lines, new MemoryStream(), ReadOnlyMemory<byte>.Empty, TestContext.CancellationToken);

        Assert.AreEqual(new WebSocketReplOutcome(WebSocketReplEnding.ProtocolViolation, "[WS] decode ended with incomplete frame"), outcome);
    }
}
