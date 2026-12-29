using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins BL-7509 as curl 8.24.0 does it: a later CONNECT of the same transfer, an FTP data connection's, sends the Basic or
/// Digest value that opened the earlier tunnel at once, a Digest one with its nonce counted on.
/// </summary>
public sealed partial class TcpConnectorTests
{
    [TestMethod]
    [DataRow("Basic dTpw", "Proxy-Authorization: Basic dTpw\r\n")]
    [DataRow(
        "Digest username=\"u\", realm=\"r\", nonce=\"a\", uri=\"example.test:80\", cnonce=\"c\", nc=00000001, qop=auth, response=\"0\"",
        "nonce=\"a\", uri=\"example.test:80\", cnonce=\"c\", nc=00000002")]
    public async Task ConnectAsync_WithAKeptProxyAuthorization_SendsItWithTheFirstConnect(string kept, string expected)
    {
        var only = new ScriptedConnection(Encoding.Latin1.GetBytes(EstablishedReply));
        var (connector, dialer) = CreateStaleDigestConnector([MeasuredClientNonceForA], only);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { ProxyAuthorizationKept = kept });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.HasCount(1, dialer.DialedEndPoints);
        StringAssert.Contains(Encoding.Latin1.GetString([.. only.Written]), expected);
        Assert.StartsWith(kept.Split(' ')[0] + " ", result.ProxyAuthorizationSent!);
    }

    // BL-7557: the next data CONNECT counts on from a refused one, as curl 8.24.0 does.
    [TestMethod]
    public async Task ConnectAsync_WithAKeptProxyAuthorizationAndARefusedTunnel_StillSaysWhatItSent()
    {
        var only = new ScriptedConnection(Encoding.Latin1.GetBytes("HTTP/1.1 502 Bad Gateway\r\nContent-Length: 0\r\n\r\n"));
        var (connector, _) = CreateStaleDigestConnector([MeasuredClientNonceForA], only);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { ProxyAuthorizationKept = "Basic dTpw" });

        Assert.AreNotEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("Basic dTpw", result.ProxyAuthorizationSent);
    }

    [TestMethod]
    [DataRow("NTLM TlRMTVNTUAAB")]
    [DataRow("Negotiate YIIB")]
    public async Task ConnectAsync_WithAKeptValueOfAConnectionBoundScheme_DoesNotSendIt(string kept)
    {
        var only = new ScriptedConnection(Encoding.Latin1.GetBytes(EstablishedReply));
        var (connector, _) = CreateStaleDigestConnector([MeasuredClientNonceForA], only);

        await ConnectLoggedAsync(connector, AuthenticatingTarget with { ProxyAuthorizationKept = kept });

        Assert.IsFalse(Encoding.Latin1.GetString([.. only.Written]).Contains(kept, StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task ConnectAsync_ThroughAPool_KeepsTheProxyAuthorizationTheTunnelWasOpenedWith()
    {
        var only = new ScriptedConnection(Encoding.Latin1.GetBytes(EstablishedReply));
        var (connector, _) = CreateStaleDigestConnector([MeasuredClientNonceForA], only);
        await using var pool = new PoolingConnector(connector, TimeProvider.System);

        var result = await pool.ConnectAsync(AuthenticatingTarget with { ProxyAuthorizationKept = "Basic dTpw" }, CancellationToken.None);

        Assert.AreEqual("Basic dTpw", result.ProxyAuthorizationSent);
        await result.Connection!.DisposeAsync();
    }
}
