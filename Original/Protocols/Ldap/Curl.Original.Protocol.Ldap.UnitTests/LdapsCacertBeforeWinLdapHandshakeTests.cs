using System.Net;
using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Pins BL-6393 (STD-281): over <c>ldaps</c> with <c>-u</c> and <c>--cacert</c>, curl 8.23.0 (WinLDAP build, measured
/// 2026-12-05 against a loopback LDAPS mock with a self-signed certificate) first checks the certificate against the CA file
/// on its own connection. A certificate the CA vouches for passes and WinLDAP's own handshake, which trusts the Windows store
/// alone, ends the bind as <c>Server Down</c> (exit 38); one it does not vouch for is curl's own exit 60,
/// <c>schannel: the certificate or certificate chain is based on an untrusted root</c>.
/// </summary>
[TestClass]
public sealed class LdapsCacertBeforeWinLdapHandshakeTests
{
    private const string Url = "ldaps://127.0.0.1:21901/dc=test";

    private static readonly NetworkCredential Alice = new("alice", "secret");

    [TestMethod]
    public async Task ExecuteAsync_WinLdapLdapsWithCredentialsAndACaTheServerMatches_OpensWinLdapsOwnConnectionAndFailsWithServerDown()
    {
        var connector = new SequenceConnector(
            ConnectResult.Connected(new ScriptedConnection()),
            ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "SEC_E_UNTRUSTED_ROOT"));

        TransferResult result = await RunAsync(connector);

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapCannotBind, "LDAP local: bind via ldap_win_bind Server Down"), result);
        Assert.AreEqual(2, connector.Targets.Count);
        Assert.IsFalse(connector.Targets[0].TrustsSystemStoreOnly);
        Assert.IsTrue(connector.Targets[1].TrustsSystemStoreOnly);
    }

    [TestMethod]
    public async Task ExecuteAsync_WinLdapLdapsWithCredentialsAndACaTheServerDoesNotMatch_FailsWithCurlsOwnExit60()
    {
        var connector = new SequenceConnector(ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "schannel: the certificate or certificate chain is based on an untrusted root"));

        TransferResult result = await RunAsync(connector);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.AreEqual("schannel: the certificate or certificate chain is based on an untrusted root", result.ErrorMessage);
        Assert.AreEqual(1, connector.Targets.Count);
        Assert.IsFalse(connector.Targets[0].TrustsSystemStoreOnly);
    }

    private static async Task<TransferResult> RunAsync(SequenceConnector connector)
    {
        var handler = new LdapProtocolHandler(connector, LdapDialect.WinLdap, new FakeLogonTokenSource(0)) { TlsUsesCustomCertificateAuthority = true };

        return await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream(), Credentials = Alice });
    }

    /// <summary>Answers each connect with the next of its results.</summary>
    private sealed class SequenceConnector(params ConnectResult[] results) : IConnector
    {
        private int next;

        public List<ConnectTarget> Targets { get; } = [];

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Targets.Add(target);
            return ValueTask.FromResult(results[next++]);
        }
    }
}
