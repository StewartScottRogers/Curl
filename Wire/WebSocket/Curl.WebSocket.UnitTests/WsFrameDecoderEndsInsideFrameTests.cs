using Curl.Testing;

namespace Curl.WebSocket;

/// <summary>
/// Pins <see cref="WsFrameDecoder.EndsInsideFrame" />, which tells the receiver the connection ended inside a
/// frame, curl 8.23.0's <c>[WS] decode ended with incomplete frame</c> (BL-6490).
/// </summary>
[TestClass]
public sealed class WsFrameDecoderEndsInsideFrameTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow("", false, DisplayName = "nothing decoded")]
    [DataRow("82 02 74 74", false, DisplayName = "whole frame")]
    [DataRow("81 00", false, DisplayName = "whole empty frame")]
    [DataRow("82", true, DisplayName = "first head byte only")]
    [DataRow("82 7e 03", true, DisplayName = "half a 16-bit length")]
    [DataRow("82 05 74 74", true, DisplayName = "payload cut short")]
    [DataRow("82 02 74 74 82", true, DisplayName = "whole frame then a new head byte")]
    public void EndsInsideFrame_AfterTheBytes_SaysWhetherAFrameIsUnfinished(string hex, bool expected)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("bytes", hex);
        var decoder = new WsFrameDecoder();

        decoder.Decode(Convert.FromHexString(hex.Replace(" ", string.Empty, StringComparison.Ordinal)));

        diagnostics.Assert("ends inside frame", expected, decoder.EndsInsideFrame);
        Assert.AreEqual(expected, decoder.EndsInsideFrame);
    }
}
