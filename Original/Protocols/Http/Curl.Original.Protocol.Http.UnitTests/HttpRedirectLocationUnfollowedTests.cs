using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins BL-7318, measured with curl 8.24.0: <c>%{redirect_url}</c> is empty after a 101, and a scheme-relative
/// <c>Location</c> with a control byte in its authority is reported as sent.
/// </summary>
[TestClass]
public sealed class HttpRedirectLocationUnfollowedTests
{
    private const string RequestUrl = "http://127.0.0.1:20731/start";

    [TestMethod]
    public void Find_LocationOnA101_IsNotReported()
    {
        HttpResponseHead head = new(
            HttpStatusLine.Parse("HTTP/1.1 101 Switching Protocols"),
            [new HttpResponseHeader("Location", "/never")],
            Encoding.Latin1.GetBytes("HTTP/1.1 101 Switching Protocols\r\nLocation: /never\r\n\r\n"),
            default);

        Assert.IsNull(HttpRedirectLocation.Find(CurlUrl.Parse(RequestUrl), head));
    }

    [TestMethod]
    [DataRow("//u\tv@127.0.0.1:8/a\tb")]
    [DataRow("//127.0.0.1\u007f:8")]
    [DataRow("//ho\u0001st?q")]
    public void Resolve_SchemeRelativeWithAControlByteInTheAuthority_IsKeptAsSent(string location) =>
        Assert.AreEqual(location, HttpRedirectLocation.Resolve(CurlUrl.Parse(RequestUrl), location));

    [TestMethod]
    public void Resolve_SchemeRelativeWithAControlByteAfterTheAuthority_IsResolved() =>
        Assert.AreEqual("http://h/a%09b", HttpRedirectLocation.Resolve(CurlUrl.Parse(RequestUrl), "//h/a\tb"));
}
