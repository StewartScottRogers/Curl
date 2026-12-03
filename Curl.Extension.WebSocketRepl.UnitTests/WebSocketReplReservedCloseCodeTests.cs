using Curl.Extension.WebSocketRepl.Session;

namespace Curl.Extension.WebSocketRepl;

[TestClass]
public sealed class WebSocketReplReservedCloseCodeTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(0)]
    [DataRow(999)]
    [DataRow(1004)]
    [DataRow(1005)]
    [DataRow(1006)]
    [DataRow(1015)]
    [DataRow(1016)]
    [DataRow(2999)]
    [DataRow(5000)]
    public async Task RunAsync_ServerCloseCodeNotAllowedOnTheWire_AnswersProtocolError1002(int code)
    {
        ScriptedConnection connection = new((0, CloseFrame(code)));

        WebSocketReplOutcome outcome = await RunAsync(connection);

        Assert.AreEqual(new WebSocketReplOutcome(WebSocketReplEnding.ProtocolViolation, "[WS] close status code is not allowed on the wire"), outcome);
        CollectionAssert.AreEqual(new byte[] { 0x88, 0x82, 0, 0, 0, 0, 0x03, 0xEA }, connection.Writes.Single());
    }

    [TestMethod]
    [DataRow(1000)]
    [DataRow(1001)]
    [DataRow(1002)]
    [DataRow(1003)]
    [DataRow(1007)]
    [DataRow(1008)]
    [DataRow(1009)]
    [DataRow(1010)]
    [DataRow(1011)]
    [DataRow(1012)]
    [DataRow(1013)]
    [DataRow(1014)]
    [DataRow(3000)]
    [DataRow(4999)]
    public async Task RunAsync_ServerCloseCodeAllowedOnTheWire_EchoesTheCode(int code)
    {
        ScriptedConnection connection = new((0, CloseFrame(code)));

        WebSocketReplOutcome outcome = await RunAsync(connection);

        Assert.AreEqual(WebSocketReplEnding.ClosedByServer, outcome.Ending);
        CollectionAssert.AreEqual(
            new byte[] { 0x88, 0x82, 0, 0, 0, 0, (byte)(code >> 8), (byte)code }, connection.Writes.Single());
    }

    [TestMethod]
    public async Task RunAsync_ServerCloseOneBytePayload_AnswersProtocolError1002()
    {
        ScriptedConnection connection = new((0, [0x88, 0x01, 0x03]));

        WebSocketReplOutcome outcome = await RunAsync(connection);

        Assert.AreEqual(WebSocketReplEnding.ProtocolViolation, outcome.Ending);
        CollectionAssert.AreEqual(new byte[] { 0x88, 0x82, 0, 0, 0, 0, 0x03, 0xEA }, connection.Writes.Single());
    }

    private static byte[] CloseFrame(int code) => [0x88, 0x02, (byte)(code >> 8), (byte)code];

    private async Task<WebSocketReplOutcome> RunAsync(ScriptedConnection connection)
    {
        using WebSocketReplLineReader lines = new(new ScriptedLineReader(false));
        using WebSocketReplSession session = new(connection, new FixedRandomSource());
        return await session.RunAsync(lines, Stream.Null, ReadOnlyMemory<byte>.Empty, TestContext.CancellationToken);
    }
}
