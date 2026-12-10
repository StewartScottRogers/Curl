using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Gopher;

/// <summary>
/// Pins STD-368 (BL-6554): a gopher selector's dot segments are removed when a dot is written
/// as <c>%2e</c> or <c>%2E</c>, as curl 8.23.0 does; <c>--path-as-is</c> keeps them. The cases
/// hold only ASCII, so they run the same on every platform.
/// </summary>
[TestClass]
public sealed class FitnessStd368Tests
{
    [TestMethod]
    [DataRow("gopher://127.0.0.1:21001/1/a/%2e%2e/b", "/b")]
    [DataRow("gopher://127.0.0.1:21001/1/%2e%2e/", "")]
    [DataRow("gopher://127.0.0.1:21001/1/a/.%2e/b", "/b")]
    [DataRow("gopher://127.0.0.1:21001/1/a/%2e./b", "/b")]
    [DataRow("gopher://127.0.0.1:21001/1/a/b/%2e%2e", "/a/")]
    [DataRow("gopher://127.0.0.1:21001/1/%2E%2e/%2e/x", "")]
    [DataRow("gopher://127.0.0.1:21001/1/a/%2E/b", "/a/b")]
    public void FromUrl_PercentEncodedDotSegments_AreRemoved(string url, string expected)
    {
        byte[]? actual = GopherSelector.FromUrl(CurlUrl.Parse(url), pathAsIs: false);

        Assert.AreEqual(expected, Encoding.ASCII.GetString(actual!));
    }

    [TestMethod]
    public void FromUrl_PathAsIs_KeepsPercentEncodedDotSegmentsDecoded()
    {
        byte[]? actual = GopherSelector.FromUrl(CurlUrl.Parse("gopher://127.0.0.1:21001/1/a/%2e%2e/b"), pathAsIs: true);

        Assert.AreEqual("/a/../b", Encoding.ASCII.GetString(actual!));
    }
}
