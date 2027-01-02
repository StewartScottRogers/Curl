using System.Net;
using Curl.Extended.Protocol.WebTransport.Session;
using Curl.Extension.Abstractions;
using Curl.Http2;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extended.Protocol.WebTransport;

/// <summary>Pins that <c>webtransport://</c> sends credentials on its CONNECT, which has an <c>authorization</c> field for them, and refuses none (BL-7722).</summary>
[TestClass]
public sealed class WebTransportCredentialsTests
{
    private static readonly CurlUrl Url = CurlUrl.Parse("webtransport://wt.example/");

    [TestMethod]
    public void Of_AUserAndPassword_SendsBasicAuthorization() =>
        AssertSent("Basic dXNlcjpwYXNzd29yZA==", new TransferContext { Url = Url, Output = Stream.Null, Credentials = new NetworkCredential("user", "password") });

    [TestMethod]
    public void Of_ABearerToken_SendsBearerAuthorization() =>
        AssertSent("Bearer token", new TransferContext { Url = Url, Output = Stream.Null, Http = new HttpRequestOptions { BearerToken = "token" } });

    private static void AssertSent(string authorization, TransferContext context)
    {
        var handler = new WebTransportProtocolHandler(new FakeDatagramConnector(null), new AcceptingTlsProvider());

        Assert.IsNull(UnderstoodRequestOptionRefusal.RefusalOf(context, handler.UnderstoodRequestOptions));
        Assert.Contains(new HeaderField("authorization", authorization), WebTransportConnectHeaderFields.Of(context));
    }
}
