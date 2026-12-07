namespace Curl.Protocol.Abstractions.UnitTests;

/// <summary>
/// STD-349 (BL-6504): curl 8.23.0 maps full-width compatibility characters in a host to ASCII on every
/// platform (measured with <c>C:\Windows\System32\curl.exe</c> on 2026-12-07: both the typed URL and a 302
/// <c>Location</c> holding the UTF-8 bytes of the full-width host reach <c>Host: localhost:&lt;port&gt;</c>).
/// </summary>
[TestClass]
public sealed class FitnessStd349Tests
{
    private const string FullWidthLocalhost = "\uFF4C\uFF4F\uFF43\uFF41\uFF4C\uFF48\uFF4F\uFF53\uFF54";

    [TestMethod]
    public void Parse_TypedFullWidthHost_MapsToAsciiLocalhost()
    {
        CurlUrl url = CurlUrl.Parse($"http://{FullWidthLocalhost}:8080/d3");

        Assert.AreEqual("localhost", url.IdnHost);
    }

    [TestMethod]
    public void Parse_LocationFullWidthHostAsUtf8BytesOfLatin1Characters_MapsToAsciiLocalhost()
    {
        byte[] utf8Bytes = System.Text.Encoding.UTF8.GetBytes($"http://{FullWidthLocalhost}:8080/fw");
        string location = System.Text.Encoding.Latin1.GetString(utf8Bytes);

        Assert.AreEqual("localhost", CurlUrl.Parse(location).IdnHost);
    }

    [TestMethod]
    public void TryParse_TypedFullWidthHost_IsAccepted()
    {
        bool parsed = CurlUrl.TryParse($"http://{FullWidthLocalhost}:8080/d3", pathAsIs: false, out _);

        Assert.IsTrue(parsed);
    }
}
