using System.Net;
using Curl.Http2;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extension.WebSocketExtendedConnect.Option;

/// <summary>
/// The options an extended CONNECT carries are sent as header fields, and the ones it cannot carry are refused by name
/// (EXT-291, ADR-1812).
/// </summary>
[TestClass]
public sealed class ExtendedConnectOptionFieldsTests
{
    [TestMethod]
    public void Of_NoOptions_SendsCurlsUserAgentOnly()
    {
        AssertFields(new TransferContext { Url = Url, Output = Stream.Null }, ("user-agent", "curl/8.24.0"));
        AssertFields(Context(new HttpRequestOptions { UserAgent = "", CookieStrings = "" }));
    }

    [TestMethod]
    public void Of_CredentialsHeadersCookieAgentAndReferer_SendsEachWithTheCustomHeadersLast() =>
        AssertFields(
            Context(new HttpRequestOptions { UserAgent = "ag", CookieStrings = "c=d", Referer = "http://r/", Headers = ["X-A: b", "X-Empty;"] }, new NetworkCredential("u", "p")),
            ("authorization", "Basic dTpw"), ("user-agent", "ag"), ("referer", "http://r/"), ("cookie", "c=d"), ("x-a", "b"), ("x-empty", ""));

    [TestMethod]
    public void Of_BearerToken_IsSentRatherThanTheCredentials() =>
        AssertFields(
            Context(new HttpRequestOptions { UserAgent = "", BearerToken = "tok", AuthSchemes = HttpAuthSchemes.Bearer }, new NetworkCredential("u", "p")),
            ("authorization", "Bearer tok"));

    [TestMethod]
    public void Of_CustomHeaderNamingAFieldOfCurls_ReplacesOrRemovesIt() =>
        AssertFields(
            Context(new HttpRequestOptions { CookieStrings = "c=d", Headers = ["Authorization: Mine", "User-Agent:", "COOKIE: e=f\r\nX-Injected: 1"] }, new NetworkCredential("u", "p")),
            ("authorization", "Mine"), ("cookie", "e=f"));

    [TestMethod]
    public void Of_ConnectionFieldsHostAndTextThatIsNoHeader_AreNotSent() =>
        AssertFields(Context(new HttpRequestOptions { UserAgent = "", Headers = ["Host: h", "Connection: close", "Upgrade: x", "Sec-WebSocket-Key: k", ":path: /x", "text", ""] }));

    [TestMethod]
    public void Of_TextOutsideAscii_IsSentAsItsCommandLineBytes() =>
        AssertFields(Context(new HttpRequestOptions { UserAgent = "é", CommandLineTextEncoding = System.Text.Encoding.UTF8 }), ("user-agent", "\u00c3\u00a9"));

    [TestMethod]
    [DataRow("wss://example.com/", null, "example.com")]
    [DataRow("wss://example.com:8443/", null, "example.com:8443")]
    [DataRow("wss://example.com:8443/", "Host: other", "other")]
    [DataRow("wss://example.com/", "Host:", "example.com")]
    public void AuthorityOf_HostHeader_ReplacesTheUrlsHost(string url, string? header, string expected) =>
        Assert.AreEqual(expected, ExtendedConnectOptionFields.AuthorityOf(new TransferContext { Url = CurlUrl.Parse(url), Output = Stream.Null, Http = new HttpRequestOptions { Headers = header is null ? [] : [header] } }));

    [TestMethod]
    [DynamicData(nameof(RefusedTransfers))]
    public void RefusalOf_AnOptionTheRequestCannotCarry_NamesIt(TransferContext context, string option) =>
        StringAssert.Contains(ExtendedConnectOptionFields.RefusalOf(context), option);

    [TestMethod]
    public void RefusalOf_WhatTheRequestCarries_IsNull()
    {
        Assert.IsNull(ExtendedConnectOptionFields.RefusalOf(new TransferContext { Url = Url, Output = Stream.Null }));
        Assert.IsNull(ExtendedConnectOptionFields.RefusalOf(new TransferContext { Url = Url, Output = Stream.Null, PostData = "x"u8.ToArray(), Http = new HttpRequestOptions { Body = Body } }));
        Assert.IsNull(ExtendedConnectOptionFields.RefusalOf(Context(new HttpRequestOptions(), new NetworkCredential("u", "p"))));
        Assert.IsNull(ExtendedConnectOptionFields.RefusalOf(Context(new HttpRequestOptions { BearerToken = "t", AuthSchemes = HttpAuthSchemes.Bearer }, new NetworkCredential("u", "p"))));
    }

    private static CurlUrl Url => CurlUrl.Parse("wss://example.com/");

    private static HttpRequestBody Body => new BytesBody("x"u8.ToArray(), "text/plain");

    private static HttpSignatureSettings Signature => new("ed25519", "key", "id", null);

    private static IEnumerable<object[]> RefusedTransfers =>
    [
        [new TransferContext { Url = Url, Output = Stream.Null, Upload = Stream.Null }, "-T"],
        [new TransferContext { Url = Url, Output = Stream.Null, NoBody = true }, "-I"],
        [new TransferContext { Url = Url, Output = Stream.Null, RangeText = "0-1" }, "-r"],
        [new TransferContext { Url = Url, Output = Stream.Null, ResumeFrom = 1 }, "-C"],
        [new TransferContext { Url = Url, Output = Stream.Null, TimeCondition = new TimeCondition(DateTimeOffset.UnixEpoch, TimeConditionKind.IfModifiedSince) }, "-z"],
        [Context(new HttpRequestOptions { Body = Body }), "-F"],
        [Context(new HttpRequestOptions { CustomMethod = "PUT" }), "-X"],
        [Context(new HttpRequestOptions { HasCookieFiles = true }), "-b <file>"],
        [Context(new HttpRequestOptions { MaySendStoredCookies = true }), "-c"],
        [Context(new HttpRequestOptions { AwsSigV4 = "aws:amz" }), "--aws-sigv4"],
        [Context(new HttpRequestOptions { HttpSignature = Signature }), "--httpsig"],
        [Context(new HttpRequestOptions { AuthSchemes = HttpAuthSchemes.Digest }, new NetworkCredential("u", "p")), "--digest"],
    ];

    private static TransferContext Context(HttpRequestOptions http, NetworkCredential? credentials = null) =>
        new() { Url = Url, Output = Stream.Null, Http = http, Credentials = credentials };

    private static void AssertFields(TransferContext context, params (string Name, string Value)[] expected) =>
        CollectionAssert.AreEqual(expected.Select(field => new HeaderField(field.Name, field.Value)).ToArray(), ExtendedConnectOptionFields.Of(context).ToArray());
}
