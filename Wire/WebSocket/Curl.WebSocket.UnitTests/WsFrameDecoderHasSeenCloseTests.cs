using Curl.Testing;

namespace Curl.WebSocket;

/// <summary>
/// Pins <see cref="WsFrameDecoder.HasSeenClose" />, which tells the receiver to stop reading as curl 8.24.0's
/// <c>seen_close</c> does (BL-6884).
/// </summary>
[TestClass]
public sealed class WsFrameDecoderHasSeenCloseTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow("", false, DisplayName = "nothing decoded")]
    [DataRow("81 02 68 69", false, DisplayName = "text frame only")]
    [DataRow("89 00", false, DisplayName = "ping only")]
    [DataRow("88 02 03 e8", true, DisplayName = "close frame")]
    [DataRow("88 02 03", false, DisplayName = "close frame cut short")]
    [DataRow("81 02 68 69 88 00", true, DisplayName = "text then empty close")]
    public void HasSeenClose_AfterTheBytes_IsTrueOnlyOnceACloseFrameIsWhole(string hex, bool expected)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("bytes", hex);
        var decoder = new WsFrameDecoder();

        decoder.Decode(Convert.FromHexString(hex.Replace(" ", string.Empty, StringComparison.Ordinal)));

        diagnostics.Assert("has seen close", expected, decoder.HasSeenClose);
        Assert.AreEqual(expected, decoder.HasSeenClose);
    }
}
