using Curl.Extension.WebSocketRepl.Session;

namespace Curl.Extension.WebSocketRepl;

/// <summary>EXT-159: a text message that is not valid UTF-8 fails the connection with close code 1007 (RFC 6455 section 8.1, ADR-1037).</summary>
[TestClass]
public sealed class FitnessExt159Tests
{
    private const string Violation = "[WS] text message is not UTF-8";

    private static readonly byte[] Close1007 = [0x88, 0x82, 0, 0, 0, 0, 0x03, 0xEF];

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task RunAsync_TextMessageNotUtf8_SendsClose1007AndShowsNothing()
    {
        ScriptedConnection connection = new((0, [0x81, 0x03, 0x61, 0xFF, 0xFE]));

        (WebSocketReplOutcome outcome, byte[] shown) = await RunAsync(connection);

        Assert.AreEqual(new WebSocketReplOutcome(WebSocketReplEnding.ProtocolViolation, Violation), outcome);
        CollectionAssert.AreEqual(Close1007, connection.Writes.Single());
        Assert.AreEqual(0, shown.Length);
    }

    [TestMethod]
    public async Task RunAsync_TextMessageEndsInsideACharacter_SendsClose1007()
    {
        ScriptedConnection connection = new((0, [0x81, 0x02, 0x61, 0xE2]));

        (WebSocketReplOutcome outcome, _) = await RunAsync(connection);

        Assert.AreEqual(WebSocketReplEnding.ProtocolViolation, outcome.Ending);
        CollectionAssert.AreEqual(Close1007, connection.Writes.Single());
    }

    [TestMethod]
    public async Task RunAsync_CharacterSplitAcrossFragmentsAndReads_IsShownWhole()
    {
        // "a" + euro sign (E2 82 AC) sent as text fragment, ping, continuation, split across reads.
        ScriptedConnection connection = new(
            (0, [0x01, 0x02, 0x61, 0xE2, 0x89, 0x00]),
            (0, [0x80, 0x02, 0x82, 0xAC]),
            (0, [0x88, 0x00]));

        (WebSocketReplOutcome outcome, byte[] shown) = await RunAsync(connection);

        Assert.AreEqual(WebSocketReplEnding.ClosedByServer, outcome.Ending);
        CollectionAssert.AreEqual(new byte[] { 0x61, 0xE2, 0x82, 0xAC, 0x0A }, shown);
    }

    [TestMethod]
    public async Task RunAsync_InvalidByteInALaterFragment_SendsClose1007()
    {
        ScriptedConnection connection = new((0, [0x01, 0x01, 0x61, 0x80, 0x01, 0xFF]));

        (WebSocketReplOutcome outcome, _) = await RunAsync(connection);

        Assert.AreEqual(WebSocketReplEnding.ProtocolViolation, outcome.Ending);
        CollectionAssert.AreEqual(Close1007, connection.Writes.Single());
    }

    [TestMethod]
    public async Task RunAsync_BinaryMessageNotUtf8_IsShownAsHexadecimal()
    {
        ScriptedConnection connection = new((0, [0x82, 0x02, 0xFF, 0xFE, 0x88, 0x00]));

        (WebSocketReplOutcome outcome, byte[] shown) = await RunAsync(connection);

        Assert.AreEqual(WebSocketReplEnding.ClosedByServer, outcome.Ending);
        CollectionAssert.AreEqual("fffe\n"u8.ToArray(), shown);
    }

    [TestMethod]
    public void IsValid_WithoutRun_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => new WebSocketReplTextValidator().IsValid(null!));

    private async Task<(WebSocketReplOutcome Outcome, byte[] Shown)> RunAsync(ScriptedConnection connection)
    {
        using WebSocketReplLineReader lines = new(new ScriptedLineReader(false));
        using WebSocketReplSession session = new(connection, new FixedRandomSource());
        using MemoryStream output = new();
        WebSocketReplOutcome outcome = await session.RunAsync(lines, output, ReadOnlyMemory<byte>.Empty, TestContext.CancellationToken);
        return (outcome, output.ToArray());
    }
}
