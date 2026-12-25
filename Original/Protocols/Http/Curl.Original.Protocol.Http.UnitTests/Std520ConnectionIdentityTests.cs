using System.Net;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// STD-520 (ADR-1677): the handler names who a request acts as when it asks for a connection, and marks the connection
/// when the request authenticates it with NTLM or Negotiate, so a pool keeps it from any other identity.
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    [DataRow("NTLM T1", HttpAuthSchemes.Ntlm, true, DisplayName = "NTLM")]
    [DataRow("Negotiate dG9rZW4=", HttpAuthSchemes.Negotiate, true, DisplayName = "Negotiate")]
    [DataRow("Basic dTpw", HttpAuthSchemes.Basic, false, DisplayName = "Basic")]
    [DataRow(null, HttpAuthSchemes.Negotiate, false, DisplayName = "Negotiate without a token")]
    public async Task ExecuteAsync_AuthorizationSent_MarksTheConnectionOnlyForAConnectionScheme(string? authorization, HttpAuthSchemes scheme, bool marks)
    {
        IdentityRecordingConnection connection = new(OkHead + "ok");
        HttpProtocolHandler handler = new(QueueConnector.For(connection), new OriginAndProxyAuthenticator(authorization, null, null));
        TransferContext context = new() { Url = CurlUrl.Parse(AuthUrl), Output = new MemoryStream(), Credentials = new NetworkCredential("u", "p", "d"), Http = new HttpRequestOptions { AuthSchemes = scheme, ServiceName = "s", SaslAuthorizationIdentity = "z" } };

        TransferResult result = await handler.ExecuteAsync(context);

        WriteResult(result);
        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        (HttpRequestIdentity, HttpAuthSchemes)[] expected = marks ? [(new HttpRequestIdentity("u", "p", "d", null, "s", "z"), scheme)] : [];
        Diagnostics.Assert("marks", expected.Length, connection.OriginMarks.Count);
        CollectionAssert.AreEqual(expected, connection.OriginMarks);
        Assert.AreEqual(0, connection.ProxyMarks);
    }

    [TestMethod]
    [DataRow("Negotiate dG9rZW4=", null, 1, DisplayName = "Negotiate to the proxy")]
    [DataRow("Negotiate dG9rZW4=", "X-Other: x", 1, DisplayName = "Negotiate to the proxy beside another --proxy-header")]
    [DataRow("Negotiate dG9rZW4=", "Proxy-Authorization: x", 0, DisplayName = "Negotiate to the proxy that a --proxy-header replaces")]
    [DataRow("Basic dTpw", null, 0, DisplayName = "Basic to the proxy")]
    public async Task ExecuteAsync_ProxyAuthorizationSent_MarksTheProxyConnectionOnlyForNegotiate(string proxyAuthorization, string? proxyHeader, int expectedMarks)
    {
        IdentityRecordingConnection connection = new(ProxyOkHead + "ok");
        HttpProtocolHandler handler = new(QueueConnector.For(connection), new OriginAndProxyAuthenticator(null, null, proxyAuthorization), proxyAuthSchemes: HttpAuthSchemes.Negotiate);

        TransferResult result = await handler.ExecuteAsync(ProxyContext("http://Example.com/a", new MemoryStream(), new HttpRequestOptions { ForwardProxy = LoopbackProxy, ProxyHeaders = proxyHeader is null ? [] : [proxyHeader] }));

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Diagnostics.Assert("proxy marks", expectedMarks, connection.ProxyMarks);
        Assert.AreEqual(expectedMarks, connection.ProxyMarks);
        Assert.IsEmpty(connection.OriginMarks);
    }

    [TestMethod]
    [DataRow(HttpAuthSchemes.Negotiate, true)]
    [DataRow(HttpAuthSchemes.Any, true)]
    [DataRow(HttpAuthSchemes.Basic, false)]
    public async Task ExecuteAsync_Connecting_NamesTheIdentityAndWhetherNegotiateIsAllowed(HttpAuthSchemes schemes, bool allowsNegotiate)
    {
        QueueConnector connector = QueueConnector.For(new TurnTakingConnection(65536, OkHead + "ok"));
        TransferContext context = new() { Url = CurlUrl.Parse(AuthUrl), Output = new MemoryStream(), Credentials = new NetworkCredential("u", "p"), Http = new HttpRequestOptions { AuthSchemes = schemes } };

        await new HttpProtocolHandler(connector, new OriginAndProxyAuthenticator(null, null, null)).ExecuteAsync(context);

        ConnectTarget target = connector.Targets.Single();
        Diagnostics.Assert("allows Negotiate", allowsNegotiate, target.AllowsNegotiate);
        Assert.AreEqual(allowsNegotiate, target.AllowsNegotiate);
        Assert.AreEqual(new HttpRequestIdentity("u", "p", string.Empty), target.RequestIdentity);
    }

    [TestMethod]
    [DataRow("http://127.0.0.1:18183/a", false)]
    [DataRow("http://@127.0.0.1:18183/a", true)]
    [DataRow("http://:@127.0.0.1:18183/a", true)]
    public async Task ExecuteAsync_ConnectingWithoutCredentials_NamesAnEmptyUserOnlyWhenTheUrlDoes(string url, bool namesEmptyUser)
    {
        QueueConnector connector = QueueConnector.For(new TurnTakingConnection(65536, OkHead + "ok"));
        TransferContext context = new() { Url = CurlUrl.Parse(url), Output = new MemoryStream(), Http = new HttpRequestOptions() };

        await new HttpProtocolHandler(connector, new OriginAndProxyAuthenticator(null, null, null)).ExecuteAsync(context);

        Assert.AreEqual(namesEmptyUser ? new HttpRequestIdentity(string.Empty, string.Empty, string.Empty) : WithoutCredential, connector.Targets.Single().RequestIdentity);
    }

    /// <summary>Who a request without any credential acts as.</summary>
    private static readonly HttpRequestIdentity WithoutCredential = new(null, null, null);

    /// <summary>A connection that answers one request with <paramref name="response" /> and records each mark the handler puts on it.</summary>
    private sealed class IdentityRecordingConnection(string response) : IConnection
    {
        private readonly TurnTakingConnection inner = new(65536, response);

        public List<(HttpRequestIdentity Identity, HttpAuthSchemes Scheme)> OriginMarks { get; } = [];

        public int ProxyMarks { get; private set; }

        public bool IsSecure => inner.IsSecure;

        public EndPoint? RemoteEndPoint => inner.RemoteEndPoint;

        public void MarkAuthenticatedAs(HttpRequestIdentity identity, HttpAuthSchemes scheme) => OriginMarks.Add((identity, scheme));

        public void MarkProxyAuthenticatedWithNegotiate() => ProxyMarks++;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => inner.ReadAsync(buffer, cancellationToken);

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => inner.WriteAsync(buffer, cancellationToken);

        public ValueTask FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }
}
