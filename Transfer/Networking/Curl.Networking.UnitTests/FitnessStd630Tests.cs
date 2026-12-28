using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// STD-630: the HTTP/2 CONNECT carries the <c>--proxy-header</c> values. Every expected list is what curl 8.24.0 sent to a
/// logging HTTP/2 proxy on this computer (BL-7474).
/// </summary>
[TestClass]
public sealed class FitnessStd630Tests
{
    private const string Pseudo = ":method=CONNECT|:authority=target.test:443";
    private const string Agent = "|user-agent=curl/8.24.0";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(null, new[] { "X-A: 1", "Proxy-Authorization: Bearer tok", "User-Agent: zz" }, "|x-a=1|proxy-authorization=Bearer tok|user-agent=zz", DisplayName = "the review's three")]
    [DataRow(null, new[] { "user-agent: zz", "X-B: 2" }, "|user-agent=zz|x-b=2", DisplayName = "User-Agent replaced")]
    [DataRow(null, new[] { "User-Agent:" }, "", DisplayName = "User-Agent removed")]
    [DataRow(null, new[] { "User-Agent;" }, "|user-agent=", DisplayName = "User-Agent emptied")]
    [DataRow("Basic dTpw", new[] { "X-A: 1" }, "|proxy-authorization=Basic dTpw" + Agent + "|x-a=1", DisplayName = "-U and a header")]
    [DataRow("Basic dTpw", new[] { "Proxy-Authorization: Bearer tok" }, Agent + "|proxy-authorization=Bearer tok", DisplayName = "-U replaced by hand")]
    [DataRow("Basic dTpw", new[] { "Proxy-Authorization:" }, Agent, DisplayName = "-U removed")]
    [DataRow(null, new[] { "X-E;", "X-N:", "X-S; v", "Junk", ":foo: 1" }, Agent + "|x-e=", DisplayName = "empty and ignored values")]
    [DataRow(null, new[] { "Host: other:1", "Connection: X-Z", "Proxy-Connection: x", "Keep-Alive: 1", "Transfer-Encoding: chunked", "UPGRADE: x", "X-Z: 1" }, Agent + "|x-z=1", DisplayName = "connection fields left out")]
    [DataRow(null, new[] { "TE: gzip" }, Agent, DisplayName = "TE without trailers")]
    [DataRow(null, new[] { "Te: gzip, Trailers" }, Agent + "|te=trailers", DisplayName = "TE with trailers")]
    [DataRow(null, new[] { "X-T : 1", "X-Sp:   v   ", "X-Tab:\tv\tw\t", "X-Up: MiXed", "Content-Length: 5", "X-D: 1", "X-D: 2" }, Agent + "|x-t=1|x-sp=v|x-tab=v\tw|x-up=MiXed|content-length=5|x-d=1|x-d=2", DisplayName = "names and values")]
    public void ConnectHeaderFields_WithProxyHeaders_SendsWhatCurlSends(string? proxyAuthorization, string[] proxyHeaders, string expectedAfterPseudoHeaders)
    {
        Diagnostics.Arrange("--proxy-header", string.Join(" ; ", proxyHeaders));

        var fields = Http2ConnectFields.Of("target.test", proxyAuthorization, "curl/8.24.0", proxyHeaders);

        var actual = string.Join('|', fields.Select(field => $"{field.Name}={field.Value}"));
        Diagnostics.Act("fields", actual);
        Diagnostics.Assert("fields", Pseudo + expectedAfterPseudoHeaders, actual);
        Assert.AreEqual(Pseudo + expectedAfterPseudoHeaders, actual);
    }
}
