using Curl.Testing;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// Pins the identity contracts of STD-520 (ADR-1677): what makes two request identities the same, that one never
/// writes a credential, and that a connection or a connect result says nothing of an identity unless told.
/// </summary>
[TestClass]
public sealed class HttpRequestIdentityTests
{
    private static readonly HttpRequestIdentity Identity = new("u", "p", "d", "token", "service", "authzid");

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void Equals_WithEveryValueTheSame_IsTrue() =>
        Assert.AreEqual(Identity, new HttpRequestIdentity("u", "p", "d", "token", "service", "authzid"));

    [TestMethod]
    [DataRow("x", "p", "d", "token", "service", "authzid")]
    [DataRow("u", "x", "d", "token", "service", "authzid")]
    [DataRow("u", "p", "x", "token", "service", "authzid")]
    [DataRow("u", "p", "d", null, "service", "authzid")]
    [DataRow("u", "p", "d", "token", null, "authzid")]
    [DataRow("u", "p", "d", "token", "service", null)]
    public void Equals_WithOneValueDifferent_IsFalse(string userName, string password, string domain, string? bearerToken, string? serviceName, string? authorizationIdentity) =>
        Assert.AreNotEqual(Identity, new HttpRequestIdentity(userName, password, domain, bearerToken, serviceName, authorizationIdentity));

    [TestMethod]
    public void Equals_NoCredentialAndAnEmptyOne_IsFalse() =>
        Assert.AreNotEqual(new HttpRequestIdentity(null, null, null), new HttpRequestIdentity(string.Empty, string.Empty, string.Empty));

    [TestMethod]
    public void ToString_NamesNoCredential()
    {
        Diagnostics.Assert("text", "HttpRequestIdentity", Identity.ToString());
        Assert.AreEqual("HttpRequestIdentity", Identity.ToString());
    }

    [TestMethod]
    public async Task MarkAuthenticatedAs_WhenNotOverridden_LeavesTheConnectionAsItWas()
    {
        await using IdentityIgnoringConnection ignoring = new();
        IConnection connection = ignoring;

        connection.MarkAuthenticatedAs(Identity, HttpAuthSchemes.Negotiate);
        connection.MarkProxyAuthenticatedWithNegotiate();

        Assert.IsNull(connection.NegotiateState);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task WithProxyAuthenticatedWithNegotiate_CopiesTheResultWithTheAnswer(bool withNegotiate)
    {
        await using IdentityIgnoringConnection connection = new();
        ConnectResult result = ConnectResult.Connected(connection);

        ConnectResult copy = result.WithProxyAuthenticatedWithNegotiate(withNegotiate);

        Diagnostics.Assert("copy", withNegotiate, copy.IsProxyAuthenticatedWithNegotiate);
        Assert.AreEqual(withNegotiate, copy.IsProxyAuthenticatedWithNegotiate);
        Assert.IsFalse(result.IsProxyAuthenticatedWithNegotiate);
        Assert.AreSame(connection, copy.Connection);
    }

    [TestMethod]
    public async Task WithTlsSessionPeer_CopiesTheResultWithThePeer()
    {
        await using IdentityIgnoringConnection connection = new();
        ConnectResult result = ConnectResult.Connected(connection);
        TlsSessionPeer peer = new("https", "example.com", 443);

        ConnectResult copy = result.WithTlsSessionPeer(peer);

        Assert.AreSame(peer, copy.TlsSessionPeer);
        Assert.IsNull(result.TlsSessionPeer);
        Assert.AreSame(connection, copy.Connection);
        Assert.IsNull(((IConnection)connection).TlsSessionPeer, "a connection that does not say");
    }

    private sealed class IdentityIgnoringConnection : IConnection
    {
        public bool IsSecure => false;

        public System.Net.EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => ValueTask.FromResult(0);

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
