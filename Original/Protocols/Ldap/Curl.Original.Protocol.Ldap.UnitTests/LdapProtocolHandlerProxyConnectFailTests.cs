using System.Net;
using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Pins curl 8.22.0 on an <c>ldap</c> URL given a proxy (BL-6087): curl's own connection asks the
/// proxy for a CONNECT tunnel, and when it is refused <c>-f</c> ends exit 22 while without it the
/// connector's exit 7 stands. Recorded with
/// <c>Record-CurlExchange.ps1 -CurlArgs -sS,-v,-p,-f,-x,http://127.0.0.1:P,ldap://example.test/</c>
/// and a <c>403</c> or <c>407</c> reply. The connector decides
/// between exit 22 and a broken reply's own code; the handler passes it on (BL-7588, ADR-2035).
/// </summary>
[TestClass]
public sealed class LdapProtocolHandlerProxyConnectFailTests
{
    private const string Refused = "CONNECT tunnel failed, response 403";

    private static readonly ProxyEndpoint Proxy = new(ProxyKind.Http, "127.0.0.1", 3128, null);

    [TestMethod]
    [DataRow(LdapDialect.WinLdap, HttpFailMode.Fail, 403, CurlExitCode.HttpReturnedError, "The requested URL returned error: 403")]
    [DataRow(LdapDialect.WinLdap, HttpFailMode.Fail, 407, CurlExitCode.HttpReturnedError, "HTTP response code said error")]
    [DataRow(LdapDialect.WinLdap, HttpFailMode.Fail, 403, CurlExitCode.RecvError, "Proxy CONNECT aborted")]
    [DataRow(LdapDialect.WinLdap, HttpFailMode.Fail, 407, CurlExitCode.WeirdServerReply, "NUL byte in header")]
    [DataRow(LdapDialect.WinLdap, HttpFailMode.Fail, 302, CurlExitCode.CouldntConnect, "CONNECT tunnel failed, response 302")]
    [DataRow(LdapDialect.WinLdap, HttpFailMode.FailWithBody, 403, CurlExitCode.CouldntConnect, Refused)]
    [DataRow(LdapDialect.WinLdap, HttpFailMode.None, 403, CurlExitCode.CouldntConnect, Refused)]
    [DataRow(LdapDialect.OpenLdap, HttpFailMode.Fail, 403, CurlExitCode.HttpReturnedError, "The requested URL returned error: 403")]
    [DataRow(LdapDialect.OpenLdap, HttpFailMode.Fail, 403, CurlExitCode.RecvError, "Proxy CONNECT aborted")]
    public async Task ExecuteAsync_ConnectorFailsTheConnect_PassesItsFailureOnAndClosesTheConnection(
        LdapDialect dialect, HttpFailMode fail, int status, CurlExitCode expectedExitCode, string expectedMessage)
    {
        var events = new RecordingTransferEvents();
        var connector = new RecordingConnector(ConnectResult.Failed(expectedExitCode, expectedMessage, null, 0, status));

        TransferResult result = await new LdapProtocolHandler(connector, dialect).ExecuteAsync(ContextOf(new HttpRequestOptions { Fail = fail }, events));

        Assert.AreEqual(TransferResult.Failure(expectedExitCode, expectedMessage), result);
        CollectionAssert.AreEqual(new[] { "closing connection #0" }, events.Lines);
        ConnectTarget target = connector.Targets.Single();
        Assert.AreSame(Proxy, target.Proxy);
        Assert.AreEqual(fail == HttpFailMode.Fail, target.FailsOnHttpErrorStatus);
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyRefusesTheConnectWithoutHttpOptions_KeepsTheConnectorsFailure()
    {
        var connector = new RecordingConnector(ConnectResult.Failed(CurlExitCode.CouldntConnect, Refused, null, 0, 403));

        TransferResult result = await new LdapProtocolHandler(connector, LdapDialect.WinLdap).ExecuteAsync(ContextOf(null, new RecordingTransferEvents()));

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.CouldntConnect, Refused), result);
        Assert.IsFalse(connector.Targets.Single().FailsOnHttpErrorStatus);
    }

    [TestMethod]
    public async Task ExecuteAsync_WinLdapThroughAProxy_OpensItsOwnConnectionWithoutTheProxy()
    {
        var connector = new FirstConnectOnlyConnector();

        await new LdapProtocolHandler(connector, LdapDialect.WinLdap).ExecuteAsync(ContextOf(new HttpRequestOptions { Fail = HttpFailMode.Fail }, new RecordingTransferEvents()));

        Assert.HasCount(2, connector.Targets);
        Assert.AreSame(Proxy, connector.Targets[0].Proxy);
        Assert.IsNull(connector.Targets[1].Proxy);
        Assert.IsFalse(connector.Targets[1].FailsOnHttpErrorStatus);
    }

    // Recorded with Record-CurlExchange.ps1 -CurlArgs -sS,-v,-x,http://127.0.0.1:P,<url> and a
    // 200 reply to the CONNECT, adding -Script with a tls step for ldaps (-k, with and without -u).
    [TestMethod]
    [DataRow("ldap://example.test/", false, CurlExitCode.CouldntResolveHost, "cleartext", "Unavailable")]
    [DataRow("ldap://example.test/", true, CurlExitCode.CouldntResolveHost, "cleartext", "Unavailable")]
    [DataRow("ldap://127.0.0.1:1/", false, CurlExitCode.CouldntConnect, "cleartext", "Timeout")]
    [DataRow("ldaps://example.test/", false, CurlExitCode.CouldntResolveHost, "encrypted", "Server Down")]
    [DataRow("ldaps://example.test/", true, CurlExitCode.CouldntResolveHost, "encrypted", "Server Down")]
    public async Task ExecuteAsync_WinLdapOwnConnectionFailsBesideAProxiedOne_EndsExit38WithTheLinesBeforeTheBind(
        string url, bool withCredentials, CurlExitCode connectFailure, string kind, string resultText)
    {
        var events = new RecordingTransferEvents();
        var connector = new FirstConnectOnlyConnector(connectFailure);
        NetworkCredential? credentials = withCredentials ? new NetworkCredential("u", "p") : null;

        TransferResult result = await new LdapProtocolHandler(connector, LdapDialect.WinLdap)
            .ExecuteAsync(ContextOf(null, events, url, credentials));

        string message = "LDAP local: bind via ldap_win_bind " + resultText;
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapCannotBind, message), result);
        CollectionAssert.AreEqual(
            new[]
            {
                "LDAP local: LDAP Vendor = Microsoft Corporation. ; LDAP Version = 510",
                "LDAP local: " + url,
                $"LDAP local: trying to establish {kind} connection",
                message,
                "shutting down connection #0",
            },
            events.Lines);
        Assert.HasCount(2, connector.Targets);
        Assert.IsFalse(connector.Targets[0].TrustsSystemStoreOnly);
        Assert.IsNull(connector.Targets[1].Proxy);
        Assert.IsEmpty(connector.First.Sent);
        Assert.IsTrue(connector.First.IsDisposed);
    }

    [TestMethod]
    [DataRow("ldap://example.test/x????", TransportSecurityLevel.None, CurlExitCode.UrlMalformat, "Bad LDAP URL: Invalid Syntax")]
    [DataRow("ldap://example.test/", TransportSecurityLevel.Required, CurlExitCode.NotBuiltIn, "LDAP local: explicit TLS not supported")]
    public async Task ExecuteAsync_WinLdapOwnConnectionFailsBesideAProxiedOne_KeepsARefusalMadeBeforeTheBind(
        string url, TransportSecurityLevel sslLevel, CurlExitCode expectedExitCode, string expectedMessage)
    {
        var connector = new FirstConnectOnlyConnector(CurlExitCode.CouldntResolveHost);

        TransferResult result = await new LdapProtocolHandler(connector, LdapDialect.WinLdap)
            .ExecuteAsync(ContextOf(null, new RecordingTransferEvents(), url, null, sslLevel));

        Assert.AreEqual(TransferResult.Failure(expectedExitCode, expectedMessage), result);
    }

    [TestMethod]
    public async Task ExecuteAsync_WinLdapOwnConnectionFailsWithoutAProxy_KeepsTheConnectorsFailure()
    {
        var events = new RecordingTransferEvents();
        var connector = new FirstConnectOnlyConnector(CurlExitCode.CouldntResolveHost);
        var context = new TransferContext { Url = CurlUrl.Parse("ldap://example.test/"), Output = new MemoryStream(), Events = events };

        TransferResult result = await new LdapProtocolHandler(connector, LdapDialect.WinLdap).ExecuteAsync(context);

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.CouldntResolveHost, FirstConnectOnlyConnector.Failure), result);
        // curl writes its LDAP lines before ldap_init, so before WinLDAP connects (BL-7700).
        CollectionAssert.AreEqual(
            new[]
            {
                LdapVerboseLines.WinLdapVendor,
                LdapVerboseLines.Url(context.Url),
                LdapVerboseLines.Establishing(false),
                FirstConnectOnlyConnector.Failure,
                "shutting down connection #0",
            },
            events.Lines);
    }

    private static TransferContext ContextOf(
        HttpRequestOptions? http,
        ITransferEvents events,
        string url = "ldap://example.test/",
        NetworkCredential? credentials = null,
        TransportSecurityLevel sslLevel = TransportSecurityLevel.None) =>
        new()
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            Events = events,
            Http = http,
            Proxy = Proxy,
            Credentials = credentials,
            SslLevel = sslLevel,
        };

    /// <summary>An <see cref="IConnector" /> that opens its first connection, fails every later one and records every target.</summary>
    private sealed class FirstConnectOnlyConnector(CurlExitCode laterExitCode = CurlExitCode.CouldntResolveHost) : IConnector
    {
        public const string Failure = "the second connect failed";

        public ScriptedConnection First { get; } = new();

        public List<ConnectTarget> Targets { get; } = [];

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Targets.Add(target);
            return ValueTask.FromResult(Targets.Count == 1
                ? ConnectResult.Connected(First)
                : ConnectResult.Failed(laterExitCode, Failure));
        }
    }
}
