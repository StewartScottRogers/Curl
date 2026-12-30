using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins BL-7641: a CONNECT's <c>407</c> whose answer cannot be sent because connecting again fails is reported on the failed
/// result, so the handle's next transfer answers it with a count of 1, as curl 8.24.0 does.
/// </summary>
public sealed partial class TcpConnectorTests
{
    // --proxy-digest, and --proxy-anyauth, which leaves out NTLM.
    [TestMethod]
    [DataRow(HttpAuthSchemes.Digest)]
    [DataRow(HttpAuthSchemes.Basic | HttpAuthSchemes.Digest | HttpAuthSchemes.Negotiate)]
    public async Task ConnectAsync_AfterARefusedReconnect_TheNextConnectAnswersThatA407FromACountOfOne(HttpAuthSchemes schemes)
    {
        var only = new ScriptedConnection(Encoding.Latin1.GetBytes(DigestChallengeWithNonce("a", stale: false)));
        var (connector, dialer) = CreateAuthenticatingConnector(schemes, only);

        var failed = await ConnectLoggedAsync(connector, AuthenticatingTarget);

        Assert.AreEqual(CurlExitCode.CouldntConnect, failed.ExitCode);
        Assert.HasCount(2, dialer.DialedEndPoints);
        Assert.IsNull(failed.ProxyAuthorizationSent);

        var next = new ScriptedConnection(Encoding.Latin1.GetBytes(EstablishedReply));
        var (retrying, _) = CreateAuthenticatingConnector(schemes, next);

        var opened = await ConnectLoggedAsync(retrying, AuthenticatingTarget with { ProxyChallengesKept = failed.ProxyRefusingChallenges });

        Assert.AreEqual(CurlExitCode.Ok, opened.ExitCode);
        Assert.AreEqual("a1", NonceAndCountOf(next));
    }

    [TestMethod]
    public async Task ConnectAsync_AnsweredOnANewConnectionThatRefusesWithoutA407_ReportsNoEarlier407()
    {
        var first = new ScriptedConnection(Encoding.Latin1.GetBytes(DigestChallengeWithNonce("a", stale: false)));
        var second = new ScriptedConnection(Encoding.Latin1.GetBytes("HTTP/1.1 403 No\r\nContent-Length: 0\r\n\r\n"));
        var (connector, _) = CreateStaleDigestConnector([MeasuredClientNonceForA], first, second);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget);

        Assert.IsEmpty(result.ProxyRefusingChallenges);
    }
}
