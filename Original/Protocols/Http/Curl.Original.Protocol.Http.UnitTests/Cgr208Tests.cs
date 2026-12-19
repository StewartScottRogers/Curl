using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins what CGR-208 of the 2026-10-25 gap report became: curl 8.22.0 reported a <c>Location</c> header of a
/// 1xx informational response in <c>%{redirect_url}</c> when the final response had none, and curl 8.24.0 does
/// not (measured 2026-12-18 with a <c>103</c> head holding <c>Location: /nowhere</c> then a <c>200</c>:
/// <c>[200 ]</c> and <c>"redirect_url":null</c>, STD-489).
/// </summary>
[TestClass]
public sealed class Cgr208Tests
{
    private const string RequestUrl = "http://127.0.0.1:20500/a";

    [TestMethod]
    public void Find_LocationOnlyInA100Head_IsNotReported() =>
        Assert.IsNull(HttpRedirectLocation.Find(CurlUrl.Parse(RequestUrl), Head("HTTP/1.1 100 Continue\r\nLocation: /zzz\r\n\r\nHTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\n")));

    [TestMethod]
    public void Find_LocationOnlyInA103Head_IsNotReported() =>
        Assert.IsNull(HttpRedirectLocation.Find(CurlUrl.Parse(RequestUrl), Head("HTTP/1.1 103 Early\r\nLocation: /nowhere\r\n\r\nHTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\n")));

    [TestMethod]
    public void Find_LocationInTheFinalHead_WinsOverTheInterimOne() =>
        Assert.AreEqual("http://127.0.0.1:20500/final", HttpRedirectLocation.Find(CurlUrl.Parse(RequestUrl), Head("HTTP/1.1 100 Continue\r\nLocation: /zzz\r\n\r\nHTTP/1.1 200 OK\r\nLocation: /final\r\n\r\n", "Location: /final")));

    private static HttpResponseHead Head(string bytes, string? finalHeader = null) =>
        new(
            HttpStatusLine.Parse("HTTP/1.1 200 OK"),
            finalHeader is null ? [] : [new HttpResponseHeader("Location", "/final")],
            Encoding.Latin1.GetBytes(bytes),
            default);
}
