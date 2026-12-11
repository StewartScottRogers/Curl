using Curl.Api.Codes;
using Curl.Api.Errors;
using Curl.Api.Options;
using Curl.Extension.Composition;
using Curl.Protocol.Abstractions;

namespace Curl.Api;

/// <summary>
/// Checks that a <see cref="CurlClient"/> request to a signed storage scheme that sets no user agent of its own reaches
/// the connector, whatever user agent the client was given and with the client's cookie store in use, and that a
/// request's own user agent or cookie is still refused as <c>-A</c> or <c>-b</c> is (BL-6547, the Surly regression of
/// v0.4.0-preview.14; ADR-1557).
/// </summary>
[TestClass]
public sealed class StorageSchemeDefaultUserAgentTests
{
    [TestMethod]
    [DataRow("s3://photos/hello.txt")]
    [DataRow("gs://photos/hello.txt")]
    [DataRow("az://photos/hello.txt")]
    [DataRow("oci://registry.example/photos:latest")]
    public async Task SendAsync_DefaultClientOptions_ReachesTheConnector(string url)
    {
        RefusingConnector connector = new();

        CurlException failure = await SendAsync(new CurlClientOptions(), Request(url), connector);

        Assert.AreEqual(CurlCode.CouldntConnect, failure.Code, failure.Message);
        Assert.IsGreaterThan(0, connector.Attempts);
    }

    [TestMethod]
    [DataRow("s3://photos/hello.txt")]
    [DataRow("gs://photos/hello.txt")]
    [DataRow("az://photos/hello.txt")]
    [DataRow("oci://registry.example/photos:latest")]
    public async Task SendAsync_ClientUserAgentSet_ReachesTheConnector(string url)
    {
        RefusingConnector connector = new();

        CurlException failure = await SendAsync(new CurlClientOptions { UserAgent = "my-app/1.0" }, Request(url), connector);

        Assert.AreEqual(CurlCode.CouldntConnect, failure.Code, failure.Message);
        Assert.IsGreaterThan(0, connector.Attempts);
    }

    [TestMethod]
    public async Task SendAsync_ClientHttpUserAgentSet_ReachesTheConnector()
    {
        RefusingConnector connector = new();
        CurlClientOptions options = new() { Http = new CurlHttpOptions { UserAgent = "my-app/1.0" } };

        CurlException failure = await SendAsync(options, Request("s3://photos/hello.txt"), connector);

        Assert.AreEqual(CurlCode.CouldntConnect, failure.Code, failure.Message);
        Assert.IsGreaterThan(0, connector.Attempts);
    }

    [TestMethod]
    public async Task SendAsync_RequestUserAgentSet_RefusesItAsUserAgentOptionBeforeConnecting()
    {
        RefusingConnector connector = new();
        CurlRequest request = Request("s3://photos/hello.txt") with { Http = new CurlHttpOptions { UserAgent = "my-app/1.0" } };

        CurlException failure = await SendAsync(new CurlClientOptions(), request, connector);

        Assert.AreEqual(CurlCode.NotBuiltIn, failure.Code);
        StringAssert.Contains(failure.Message, "s3:// does not support -A/--user-agent;");
        Assert.AreEqual(0, connector.Attempts);
    }

    [TestMethod]
    [DataRow("s3://photos/hello.txt")]
    [DataRow("gs://photos/hello.txt")]
    [DataRow("az://photos/hello.txt")]
    [DataRow("oci://registry.example/photos:latest")]
    public async Task SendAsync_ClientCookieStoreInUse_ReachesTheConnectorAndKeepsTheStoredCookie(string url)
    {
        const string StoredCookie = "example.com\tFALSE\t/\tFALSE\t0\tname\tvalue";
        RefusingConnector connector = new();
        await using CurlClient client = Client(new CurlClientOptions(), connector);
        client.Cookies.Add(StoredCookie);

        CurlException failure = await Assert.ThrowsExactlyAsync<CurlException>(() => client.SendAsync(Request(url), CancellationToken.None));

        Assert.AreEqual(CurlCode.CouldntConnect, failure.Code, failure.Message);
        Assert.IsGreaterThan(0, connector.Attempts);
        CollectionAssert.Contains(client.Cookies.GetLines().ToList(), StoredCookie);
    }

    [TestMethod]
    public async Task SendAsync_RequestCookieSet_RefusesItAsCookieOptionBeforeConnecting()
    {
        RefusingConnector connector = new();
        CurlRequest request = Request("s3://photos/hello.txt") with { Http = new CurlHttpOptions { Cookie = "name=value" } };

        CurlException failure = await SendAsync(new CurlClientOptions(), request, connector);

        Assert.AreEqual(CurlCode.NotBuiltIn, failure.Code);
        StringAssert.Contains(failure.Message, "s3:// does not support -b/--cookie;");
        Assert.AreEqual(0, connector.Attempts);
    }

    [TestMethod]
    public void SignsRequestsOf_NoUrl_IsFalse() =>
        Assert.IsFalse(SignedStorageSchemes.SignsRequestsOf(null));

    [TestMethod]
    public void WithRequestUserAgentOnly_OtherScheme_KeepsTheClientUserAgent()
    {
        EasyOptions options = new() { Http = new() { UserAgent = "my-app/1.0" } };

        Assert.AreEqual("my-app/1.0", SignedStorageSchemes.WithRequestUserAgentOnly(options, new CurlRequest(HttpMethod.Get, "http://host/")).Http.UserAgent);
    }

    [TestMethod]
    public void WithRequestUserAgentOnly_UrlWithNoScheme_KeepsTheClientUserAgent()
    {
        EasyOptions options = new() { Http = new() { UserAgent = "my-app/1.0" } };

        Assert.AreEqual("my-app/1.0", SignedStorageSchemes.WithRequestUserAgentOnly(options, new CurlRequest(HttpMethod.Get, "host/s3")).Http.UserAgent);
    }

    [TestMethod]
    public void WithRequestUserAgentOnly_UpperCaseSignedScheme_DropsTheClientUserAgent()
    {
        EasyOptions options = new() { Http = new() { UserAgent = "my-app/1.0" } };

        Assert.IsNull(SignedStorageSchemes.WithRequestUserAgentOnly(options, new CurlRequest(HttpMethod.Get, "ABFSS://c@a.dfs.core.windows.net/f")).Http.UserAgent);
    }

    private static CurlRequest Request(string url) => new(HttpMethod.Get, url)
    {
        Authentication = new CurlAuthenticationOptions { UserName = "AKIAIOSFODNN7EXAMPLE", Password = "czNjcmV0" },
    };

    private static async Task<CurlException> SendAsync(CurlClientOptions options, CurlRequest request, RefusingConnector connector)
    {
        await using CurlClient client = Client(options, connector);
        return await Assert.ThrowsExactlyAsync<CurlException>(() => client.SendAsync(request, CancellationToken.None));
    }

    private static CurlClient Client(CurlClientOptions options, RefusingConnector connector) =>
        CurlClient.Create(options, _ => null, services => ExtendedProtocolHandlers.Create(services with { Connector = connector }), ExtensionHookActivation.Registered);

    /// <summary>A connector that counts each connection asked of it and refuses every one, so nothing is sent.</summary>
    private sealed class RefusingConnector : IConnector
    {
        public int Attempts { get; private set; }

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Attempts++;
            return ValueTask.FromResult(ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused by the test"));
        }
    }
}
