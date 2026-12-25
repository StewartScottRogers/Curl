using System.Net;
using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Pins BL-5285 and BL-5461: over <c>ldaps</c> with <c>-u</c>, the WinLDAP build's connect trusts
/// only the Windows store, and a handshake the connector refuses ends the transfer with curl's own
/// exit 60, not the bind's <c>Server Down</c>. <c>-k</c> is the connector's to honour (ADR-0992).
/// </summary>
[TestClass]
public sealed class LdapsInsecureWinLdapTests
{
    private static readonly NetworkCredential Alice = new("alice", "secret");

    private static async Task<(TransferResult Result, RecordingConnector Connector)> RunAsync(LdapDialect dialect, string url, ConnectResult connect)
    {
        var connector = new RecordingConnector(connect);
        var handler = new LdapProtocolHandler(connector, dialect, new FakeLogonTokenSource(0));

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(url), Output = new MemoryStream(), Credentials = Alice });

        return (result, connector);
    }

    [TestMethod]
    public async Task ExecuteAsync_WinLdapLdapsWithCredentialsUntrusted_FailsWithCurlsOwnExit60()
    {
        (TransferResult result, RecordingConnector connector) = await RunAsync(LdapDialect.WinLdap, "ldaps://127.0.0.1:21900/dc=test", ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "untrusted"));

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.AreEqual("untrusted", result.ErrorMessage);
        Assert.IsTrue(connector.Targets.Single().TrustsSystemStoreOnly);
    }

    [TestMethod]
    public async Task ExecuteAsync_OpenLdapLdapsWithCredentialsUntrusted_KeepsTheConnectFailure()
    {
        (TransferResult result, RecordingConnector connector) = await RunAsync(LdapDialect.OpenLdap, "ldaps://127.0.0.1:21900/dc=test", ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "untrusted"));

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.IsFalse(connector.Targets.Single().TrustsSystemStoreOnly);
    }

    [TestMethod]
    public async Task ExecuteAsync_WinLdapLdapWithCredentialsRefused_KeepsTheConnectFailure()
    {
        (TransferResult result, RecordingConnector connector) = await RunAsync(LdapDialect.WinLdap, "ldap://127.0.0.1:21900/dc=test", ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused"));

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.IsFalse(connector.Targets.Single().TrustsSystemStoreOnly);
    }
}
