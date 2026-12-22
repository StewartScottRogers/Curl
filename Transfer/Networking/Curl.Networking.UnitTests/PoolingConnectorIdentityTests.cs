using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Pins STD-520 (ADR-1677): a connection NTLM or Negotiate authenticated goes only to a request of the same
/// identity, at the origin and at the proxy, and any other request opens its own. The Negotiate answers are those of
/// curl 8.24.0 with MIT Kerberos against Apache's <c>mod_auth_gssapi</c> (measured, BL-6976 Notes).
/// </summary>
[TestClass]
public sealed class PoolingConnectorIdentityTests
{
    private const HttpAuthSchemes AnyAuth = HttpAuthSchemes.Basic | HttpAuthSchemes.Digest | HttpAuthSchemes.Negotiate;

    private static readonly HttpRequestIdentity Nobody = new(null, null, null);

    private static readonly HttpRequestIdentity EmptyUser = new(string.Empty, string.Empty, string.Empty);

    private static readonly HttpRequestIdentity OtherUser = new("x", string.Empty, string.Empty);

    private static readonly ProxyEndpoint Proxy = new(ProxyKind.Http, "proxy.example", 3128, new System.Net.NetworkCredential("u", "p"));

    private readonly FakeConnector _inner = new();
    private readonly ManualTimeProvider _time = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("no credentials", false, DisplayName = "--negotiate -u : then no credentials")]
    [DataRow("other user", false, DisplayName = "--negotiate -u : then -u x:")]
    [DataRow("other user", true, DisplayName = "--negotiate -u : then --negotiate -u x:")]
    [DataRow("no credentials", true, DisplayName = "--negotiate -u : then --negotiate")]
    [DataRow("same user", false, DisplayName = "--negotiate -u : then -u :")]
    public async Task ConnectAsync_AfterNegotiate_OpensANewConnectionForAnotherIdentity(string identity, bool allowsNegotiate)
    {
        await using PoolingConnector pool = new(_inner, _time);
        await LeaveAuthenticatedAsync(pool, EmptyUser, HttpAuthSchemes.Negotiate);

        ConnectResult second = await pool.ConnectAsync(Target(IdentityNamed(identity), allowsNegotiate), CancellationToken.None);

        Diagnostics.Assert("reused", false, second.IsReused);
        Assert.IsFalse(second.IsReused);
        Assert.HasCount(2, _inner.Opened);
        await second.Connection!.DisposeAsync();
    }

    [TestMethod]
    public async Task ConnectAsync_AfterNegotiate_ForATransferThatNamesNoIdentity_OpensANewConnection()
    {
        await using PoolingConnector pool = new(_inner, _time);
        await LeaveAuthenticatedAsync(pool, Nobody, HttpAuthSchemes.Negotiate);

        ConnectResult second = await pool.ConnectAsync(new ConnectTarget("origin.example", 80, false) { PoolScheme = "http" }, CancellationToken.None);

        Assert.IsFalse(second.IsReused);
        await second.Connection!.DisposeAsync();
    }

    [TestMethod]
    public async Task ConnectAsync_AfterNegotiate_ReusesTheConnectionForTheSameIdentity()
    {
        await using PoolingConnector pool = new(_inner, _time);
        await LeaveAuthenticatedAsync(pool, EmptyUser, HttpAuthSchemes.Negotiate);

        ConnectResult second = await pool.ConnectAsync(Target(EmptyUser with { }, allowsNegotiate: true), CancellationToken.None);

        Diagnostics.Assert("reused", true, second.IsReused);
        Assert.IsTrue(second.IsReused);
        await second.Connection!.DisposeAsync();
    }

    [TestMethod]
    [DataRow("no credentials", false)]
    [DataRow("other user", false)]
    [DataRow("same user", true)]
    public async Task ConnectAsync_AfterNtlm_ReusesTheConnectionOnlyForTheSameCredentials(string identity, bool reuses)
    {
        await using PoolingConnector pool = new(_inner, _time);
        await LeaveAuthenticatedAsync(pool, EmptyUser, HttpAuthSchemes.Ntlm);

        ConnectResult second = await pool.ConnectAsync(Target(IdentityNamed(identity), allowsNegotiate: false), CancellationToken.None);

        Diagnostics.Assert("reused", reuses, second.IsReused);
        Assert.AreEqual(reuses, second.IsReused);
        await second.Connection!.DisposeAsync();
    }

    [TestMethod]
    public async Task ConnectAsync_WithAnUnauthenticatedConnection_ReusesItForAnyIdentity()
    {
        await using PoolingConnector pool = new(_inner, _time);
        await HandBackAsync(await pool.ConnectAsync(Target(Nobody, allowsNegotiate: false), CancellationToken.None));

        ConnectResult second = await pool.ConnectAsync(Target(EmptyUser, allowsNegotiate: true), CancellationToken.None);

        Assert.IsTrue(second.IsReused);
        await second.Connection!.DisposeAsync();
    }

    [TestMethod]
    public async Task ConnectAsync_WithBothKindsIdle_TakesTheAuthenticatedConnectionForItsIdentity()
    {
        // Measured: --negotiate, nothing, --negotiate, nothing, ... opens two connections and then reuses each in turn.
        await using PoolingConnector pool = new(_inner, _time);
        ConnectResult authenticated = await pool.ConnectAsync(Target(EmptyUser, allowsNegotiate: true), CancellationToken.None);
        authenticated.Connection!.MarkAuthenticatedAs(EmptyUser, HttpAuthSchemes.Negotiate);
        await HandBackAsync(await pool.ConnectAsync(Target(Nobody, allowsNegotiate: false), CancellationToken.None));
        await HandBackAsync(authenticated);

        ConnectResult again = await pool.ConnectAsync(Target(EmptyUser, allowsNegotiate: true), CancellationToken.None);
        ConnectResult nobody = await pool.ConnectAsync(Target(Nobody, allowsNegotiate: false), CancellationToken.None);

        Diagnostics.Assert("connection numbers", (0L, 1L), (again.ConnectionNumber, nobody.ConnectionNumber));
        Assert.AreEqual((0L, 1L), (again.ConnectionNumber, nobody.ConnectionNumber));
        Assert.IsTrue(again.IsReused);
        Assert.IsTrue(nobody.IsReused);
        await again.Connection!.DisposeAsync();
        await nobody.Connection!.DisposeAsync();
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ConnectAsync_WithAMultiplexedConnectionNegotiateAuthenticated_SharesItOnlyWithItsIdentity(bool sameIdentity)
    {
        await using PoolingConnector pool = new(_inner, _time);
        ConnectResult first = await pool.ConnectAsync(Target(EmptyUser, allowsNegotiate: true), CancellationToken.None);
        first.Connection!.TryHoldSession(new MultiplexingSession());
        first.Connection.MarkAuthenticatedAs(EmptyUser, HttpAuthSchemes.Negotiate);

        ConnectResult second = await pool.ConnectAsync(Target(sameIdentity ? EmptyUser : Nobody, sameIdentity), CancellationToken.None);

        Diagnostics.Assert("shared", sameIdentity, second.IsReused);
        Assert.AreEqual(sameIdentity, second.IsReused);
        await second.Connection!.DisposeAsync();
        await first.Connection.DisposeAsync();
    }

    [TestMethod]
    [DataRow(HttpAuthSchemes.Basic, false)]
    [DataRow(HttpAuthSchemes.Negotiate, true)]
    [DataRow(AnyAuth, true)]
    public async Task ConnectAsync_AfterNegotiateToAForwardProxy_ReusesTheConnectionOnlyWhenNegotiateMayAnswerTheProxy(HttpAuthSchemes schemes, bool reuses)
    {
        await using ConnectionCache cache = new(_time);
        ConnectTarget target = new(Proxy.Host, Proxy.Port, false) { PoolScheme = "http", IsForwardProxy = true, ForwardProxy = Proxy };
        ConnectResult first = await GroupPool(_inner, cache, HttpAuthSchemes.Negotiate).ConnectAsync(target, CancellationToken.None);
        first.Connection!.MarkProxyAuthenticatedWithNegotiate();
        await HandBackAsync(first);

        ConnectResult second = await GroupPool(_inner, cache, schemes).ConnectAsync(target, CancellationToken.None);

        Diagnostics.Assert("reused", reuses, second.IsReused);
        Assert.AreEqual(reuses, second.IsReused);
        await second.Connection!.DisposeAsync();
    }

    [TestMethod]
    [DataRow(true, HttpAuthSchemes.Basic, false)]
    [DataRow(true, HttpAuthSchemes.Negotiate, true)]
    [DataRow(false, HttpAuthSchemes.Basic, true)]
    public async Task ConnectAsync_ThroughATunnel_ReusesOneNegotiateOpenedOnlyWhenNegotiateMayAnswerTheProxy(bool openedWithNegotiate, HttpAuthSchemes schemes, bool reuses)
    {
        await using ConnectionCache cache = new(_time);
        ConnectTarget target = new("origin.example", 80, false) { PoolScheme = "http", Proxy = Proxy };
        TunnelOpeningConnector tunnels = new(_inner, openedWithNegotiate);
        await HandBackAsync(await GroupPool(tunnels, cache, AnyAuth).ConnectAsync(target, CancellationToken.None));

        ConnectResult second = await GroupPool(_inner, cache, schemes).ConnectAsync(target, CancellationToken.None);

        Diagnostics.Assert("reused", reuses, second.IsReused);
        Assert.AreEqual(reuses, second.IsReused);
        await second.Connection!.DisposeAsync();
    }

    [TestMethod]
    [DataRow(true, HttpAuthSchemes.Negotiate, false)]
    [DataRow(true, HttpAuthSchemes.Basic, true)]
    [DataRow(false, HttpAuthSchemes.Negotiate, true)]
    public async Task ConnectMultiplexedSessionAsync_OpenedThroughAProxyNegotiateMayHaveAnswered_IsNotReusedWithoutNegotiate(bool throughProxy, HttpAuthSchemes openingSchemes, bool reuses)
    {
        await using ConnectionCache cache = new(_time);
        ConnectTarget target = new("origin.example", 443, true) { PoolScheme = "https", Proxy = throughProxy ? Proxy : null };
        SessionOpeningConnector sessions = new(_inner);
        await HandBackAsync(await GroupPool(sessions, cache, openingSchemes).ConnectMultiplexedSessionAsync(target, NoSession, CancellationToken.None));

        ConnectResult second = await GroupPool(sessions, cache, HttpAuthSchemes.Basic).ConnectMultiplexedSessionAsync(target, NoSession, CancellationToken.None);

        Diagnostics.Assert("reused", reuses, second.IsReused);
        Assert.AreEqual(reuses, second.IsReused);
        await second.Connection!.DisposeAsync();
    }

    [TestMethod]
    public async Task Over_KeepsTheProxyAuthSchemes()
    {
        await using ConnectionCache cache = new(_time);

        Assert.AreEqual(AnyAuth, GroupPool(_inner, cache, AnyAuth).Over(new FakeConnector()).ProxyAuthSchemes);
        Assert.AreEqual(HttpAuthSchemes.Basic, new PoolingConnector(_inner, cache, configuration: null).ProxyAuthSchemes);
    }

    private static PoolingConnector GroupPool(IConnector inner, ConnectionCache cache, HttpAuthSchemes schemes) =>
        new(inner, cache, configuration: null) { ProxyAuthSchemes = schemes };

    private static IConnection NoSession(IMultiplexedConnection connection) =>
        throw new InvalidOperationException("The connector opens the session itself.");

    private static HttpRequestIdentity IdentityNamed(string name) => name switch
    {
        "no credentials" => Nobody,
        "other user" => OtherUser,
        _ => EmptyUser,
    };

    private static ConnectTarget Target(HttpRequestIdentity identity, bool allowsNegotiate) =>
        new("origin.example", 80, false) { PoolScheme = "http", RequestIdentity = identity, AllowsNegotiate = allowsNegotiate };

    private static async Task LeaveAuthenticatedAsync(PoolingConnector pool, HttpRequestIdentity identity, HttpAuthSchemes scheme)
    {
        ConnectResult first = await pool.ConnectAsync(Target(identity, scheme == HttpAuthSchemes.Negotiate), CancellationToken.None);
        first.Connection!.MarkAuthenticatedAs(identity, scheme);
        await HandBackAsync(first);
    }

    private static async Task HandBackAsync(ConnectResult connect)
    {
        connect.Connection!.MarkReusable();
        await connect.Connection.DisposeAsync();
    }

    /// <summary>Opens connections that say whether the CONNECT that opened their tunnel carried a Negotiate value.</summary>
    private sealed class TunnelOpeningConnector(FakeConnector inner, bool withNegotiate) : IConnector
    {
        public async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            (await inner.ConnectAsync(target, cancellationToken)).WithProxyAuthenticatedWithNegotiate(withNegotiate);
    }

    /// <summary>Opens a multiplexed session as a plain scripted connection.</summary>
    private sealed class SessionOpeningConnector(FakeConnector inner) : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) => inner.ConnectAsync(target, cancellationToken);

        public ValueTask<ConnectResult> ConnectMultiplexedSessionAsync(ConnectTarget target, Func<IMultiplexedConnection, IConnection> openSession, CancellationToken cancellationToken) =>
            inner.ConnectAsync(target, cancellationToken);
    }

    /// <summary>A session that carries a hundred transfers at once, as an HTTP/2 one does.</summary>
    private sealed class MultiplexingSession : IConnectionSession
    {
        public int? ConcurrentTransferLimit => 100;

        public ValueTask ShutDownAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
