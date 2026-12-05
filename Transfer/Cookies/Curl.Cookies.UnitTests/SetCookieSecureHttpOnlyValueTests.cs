using Curl.Protocol.Abstractions;

namespace Curl.Cookies;

/// <summary>
/// Pins that a <c>Secure</c> or <c>HttpOnly</c> attribute that carries a value is still the flag, as curl 8.23.0 does
/// (BL-6377, STD-287). Measured on 2026-12-04 with the reference curl 8.23.0 (<c>Record-CurlExchange.ps1 -Tls</c>, <c>-c -</c>):
/// <c>Secure=1</c>, <c>Secure=</c>, <c>Secure=1=2</c> and <c>Secure =x</c> print TRUE in the secure column, and
/// <c>HttpOnly=yes</c>, <c>HttpOnly=</c> and <c>HttpOnly =x</c> print the <c>#HttpOnly_</c> prefix.
/// </summary>
[TestClass]
public sealed class SetCookieSecureHttpOnlyValueTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_790_458_978);

    [TestMethod]
    [DataRow("a=1; Secure=1; Path=/")]
    [DataRow("a=1; Secure=; Path=/")]
    [DataRow("a=1; Secure=1=2")]
    [DataRow("a=1; SECURE =x")]
    [DataRow("a=1; secure=yes")]
    public void Parse_SecureWithAValue_IsSecure(string header)
    {
        Cookie? cookie = SetCookieParser.Parse(header, CurlUrl.Parse("https://w.test/"), Now, out string? refusal);

        Assert.IsNull(refusal);
        Assert.IsNotNull(cookie);
        Assert.IsTrue(cookie.IsSecure);
    }

    [TestMethod]
    [DataRow("a=1; Secure=1")]
    [DataRow("a=1; Secure=")]
    public void Parse_SecureWithAValueOverPlainHttp_IsRefusedLikeTheBareFlag(string header)
    {
        Cookie? cookie = SetCookieParser.Parse(header, CurlUrl.Parse("http://w.test/"), Now, out string? refusal);

        Assert.IsNull(cookie);
        Assert.AreEqual("skipped cookie because not 'secure'", refusal);
    }

    [TestMethod]
    [DataRow("a=1; HttpOnly=yes")]
    [DataRow("a=1; HttpOnly=1")]
    [DataRow("a=1; httponly=")]
    [DataRow("a=1; HttpOnly =x")]
    public void Parse_HttpOnlyWithAValue_IsHttpOnly(string header)
    {
        Cookie? cookie = SetCookieParser.Parse(header, CurlUrl.Parse("http://w.test/"), Now, out string? refusal);

        Assert.IsNull(refusal);
        Assert.IsNotNull(cookie);
        Assert.IsTrue(cookie.IsHttpOnly);
        Assert.IsFalse(cookie.IsSecure);
    }

    [TestMethod]
    public void Parse_EmptyPathValue_StillKeepsTheCookieWithoutThePath()
    {
        Cookie? cookie = SetCookieParser.Parse("a=1; Path=", CurlUrl.Parse("http://w.test/x/y"), Now, out string? refusal);

        Assert.IsNull(refusal);
        Assert.IsNotNull(cookie);
        Assert.IsFalse(cookie.IsSecure);
        Assert.IsFalse(cookie.IsHttpOnly);
    }
}
