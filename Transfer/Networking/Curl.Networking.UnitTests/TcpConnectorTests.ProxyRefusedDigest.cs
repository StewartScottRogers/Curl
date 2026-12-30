using System.Text;
using System.Text.RegularExpressions;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins BL-7609 for a CONNECT as curl 8.24.0 does it: after a refused Digest answer the next transfer's first CONNECT sends
/// the kept answer, or answers the kept challenges, and a <c>407</c> to it is answered by sending that once more.
/// </summary>
public sealed partial class TcpConnectorTests
{
    private const string KeptDigestAnswer =
        "Digest username=\"u\", realm=\"r\", nonce=\"a\", uri=\"example.test:80\", cnonce=\"c\", nc=00000001, qop=auth, response=\"0\"";

    // curl's Windows build keeps the answer: aaa2, aaa3. Its Linux build keeps the refusing 407's challenge: b1, b2.
    [TestMethod]
    [DataRow(KeptDigestAnswer, null, "a2 a3")]
    [DataRow(null, "Digest realm=\"r\", nonce=\"b\", qop=\"auth\"", "b1 b2")]
    public async Task ConnectAsync_AfterARefusedDigestTunnel_SendsTheKeptLoginOnceMore(string? kept, string? challenge, string expected)
    {
        var first = new ScriptedConnection(Encoding.Latin1.GetBytes(DigestChallengeWithNonce("c", stale: false)));
        var second = new ScriptedConnection(Encoding.Latin1.GetBytes(DigestChallengeWithNonce("d", stale: false)));
        var (connector, dialer) = CreateStaleDigestConnector([MeasuredClientNonceForA, MeasuredClientNonceForB], first, second);
        var target = AuthenticatingTarget with
        {
            ProxyAuthorizationKept = kept,
            ProxyChallengesKept = challenge is null ? [] : [challenge],
            ProxyDigestStaysAvailable = true,
        };

        var result = await ConnectLoggedAsync(connector, target);

        Assert.AreEqual(expected, $"{NonceAndCountOf(first)} {NonceAndCountOf(second)}");
        Assert.HasCount(2, dialer.DialedEndPoints);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        StringAssert.Contains(result.ProxyRefusingChallenges.Single(), "nonce=\"d\"");
    }

    // Without an earlier refusal a kept challenge's answer is not sent again: the handle holds the nonce and gives up.
    [TestMethod]
    public async Task ConnectAsync_AnsweringAKeptChallengeAfterNoRefusal_GivesUpOnTheNext407()
    {
        var only = new ScriptedConnection(Encoding.Latin1.GetBytes(DigestChallengeWithNonce("c", stale: false)));
        var (connector, dialer) = CreateStaleDigestConnector([MeasuredClientNonceForA], only);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { ProxyChallengesKept = ["Digest realm=\"r\", nonce=\"b\", qop=\"auth\""] });

        Assert.AreEqual("b1", NonceAndCountOf(only));
        Assert.HasCount(1, dialer.DialedEndPoints);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
    }

    [TestMethod]
    public async Task ConnectAsync_AKeptAnswerMetByAStaleNonce_IsAnsweredWithTheNewOne()
    {
        var first = new ScriptedConnection(Encoding.Latin1.GetBytes(DigestChallengeWithNonce("c", stale: true)));
        var second = new ScriptedConnection(Encoding.Latin1.GetBytes(EstablishedReply));
        var (connector, _) = CreateStaleDigestConnector([MeasuredClientNonceForA], first, second);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { ProxyAuthorizationKept = KeptDigestAnswer, ProxyDigestStaysAvailable = true });

        Assert.AreEqual("a2 c1", $"{NonceAndCountOf(first)} {NonceAndCountOf(second)}");
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsEmpty(result.ProxyRefusingChallenges);
    }

    [TestMethod]
    public async Task ConnectAsync_ATunnelRefusedWithoutA407_ReportsNoRefusingChallenges()
    {
        var only = new ScriptedConnection(Encoding.Latin1.GetBytes("HTTP/1.1 403 No\r\nProxy-Authenticate: Digest nonce=\"a\"\r\nContent-Length: 0\r\n\r\n"));
        var (connector, _) = CreateStaleDigestConnector([MeasuredClientNonceForA], only);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget);

        Assert.IsEmpty(result.ProxyRefusingChallenges);
    }

    private static string NonceAndCountOf(ScriptedConnection connection)
    {
        var written = Encoding.Latin1.GetString([.. connection.Written]);
        return Regex.Match(written, "nonce=\"(\\w+)\"").Groups[1].Value + int.Parse(Regex.Match(written, @"nc=(\d+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
    }
}
