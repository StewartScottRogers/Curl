namespace Curl.Protocol.Abstractions.UnitTests;

/// <summary>
/// STD-334 (BL-6488): curl 8.23.0's WinIDN build reads host bytes as UTF-8 (measured with
/// <c>C:\Windows\System32\curl.exe</c> on 2026-12-07), so a UTF-8 host given as percent escapes, as the bytes
/// of a <c>Location</c> header (one Latin-1 character per byte), or typed on the command line converts to
/// the same name on every platform; a byte that is not UTF-8 is refused with exit 3. Also STD-349: full-width
/// compatibility characters map to ASCII (BL-6504).
/// </summary>
[TestClass]
public sealed class FitnessStd334Tests
{
    [TestMethod]
    [DataRow("http://b%C3%BCcher.localhost:8080/d", "xn--bcher-kva.localhost")]
    [DataRow("http://%E2%82%AC.localhost:8080/d", "xn--lzg.localhost")]
    [DataRow("http://bücher.localhost:8080/d", "xn--bcher-kva.localhost")]
    [DataRow("http://€.localhost:8080/d", "xn--lzg.localhost")]
    [DataRow("http://\u00C3\u00BC.localhost:8080/p", "xn--tda.localhost")]
    [DataRow("http://\u00E2\u0082\u00AC.localhost:8080/p", "xn--lzg.localhost")]
    [DataRow("http://b\u00C3\u00BCcher.localhost:8080/p", "xn--bcher-kva.localhost")]
    [DataRow("http://%EF%BD%8C%EF%BD%8F%EF%BD%83%EF%BD%81%EF%BD%8C%EF%BD%88%EF%BD%8F%EF%BD%93%EF%BD%94:8080/fw", "localhost")]
    [DataRow("http://ｌｏｃａｌｈｏｓｔ:8080/d3", "localhost")]
    public void Parse_NonAsciiHostAsUtf8_ConvertsTheSameOnEveryPlatform(string url, string expectedIdnHost)
    {
        Assert.AreEqual(expectedIdnHost, CurlUrl.Parse(url).IdnHost);
    }

    [TestMethod]
    public void Parse_LocationHostOfUtf8BytesAsLatin1Characters_IsTheUtf8Host()
    {
        string location = System.Text.Encoding.Latin1.GetString([.. "http://b"u8, 0xC3, 0xBC, .. "cher.localhost:8080/p"u8]);

        Assert.AreEqual("xn--bcher-kva.localhost", CurlUrl.Parse(location).IdnHost);
    }

    [TestMethod]
    public void TryParse_PercentEscapedByteThatIsNotUtf8_IsRefused()
    {
        bool parsed = CurlUrl.TryParse("http://b%FCcher.localhost:8080/d", pathAsIs: false, out _);

        Assert.IsFalse(parsed);
    }
}
