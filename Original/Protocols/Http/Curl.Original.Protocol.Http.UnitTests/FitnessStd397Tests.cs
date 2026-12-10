using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins STD-397 (BL-6629): a <c>Location</c> whose host is a non-canonical IPv4 address is
/// reported with the dotted quad, as curl 8.23.0 reports it.
/// </summary>
[TestClass]
public sealed class FitnessStd397Tests
{
    private static readonly CurlUrl RequestUrl = CurlUrl.Parse("http://127.0.0.1:18731/r1");

    [TestMethod]
    [DataRow("http://2130706433:18732/echo", "http://127.0.0.1:18732/echo", DisplayName = "decimal")]
    [DataRow("http://0x7f.1:18732/x", "http://127.0.0.1:18732/x", DisplayName = "hex")]
    [DataRow("http://127.0.0.%31:18732/echo", "http://127.0.0.1:18732/echo", DisplayName = "percent-encoded")]
    [DataRow("http://u:p@2130706433/a", "http://u:p@127.0.0.1/a", DisplayName = "user information, no port")]
    [DataRow("http://Example.com:80/a", "http://Example.com:80/a", DisplayName = "name kept")]
    [DataRow("http://[::1]:80/a", "http://[::1]:80/a", DisplayName = "ipv6 kept")]
    public void Resolve_NonCanonicalIPv4Host_IsDottedQuad(string location, string expected)
    {
        Assert.AreEqual(expected, HttpRedirectLocation.Resolve(RequestUrl, location, driveLetters: false));
    }
}
