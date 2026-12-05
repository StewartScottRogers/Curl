using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Drives <see cref="TcpConnector" /> through <c>--proxy-anyauth</c> against a proxy that refuses a
/// Digest answer with a second <c>407</c> offering Basic: curl 8.23.0 sends Basic on the same
/// kept-alive connection and ends with exit 7 on the final <c>403</c> (upstream test2824, BL-6263).
/// </summary>
public sealed partial class TcpConnectorTests
{
    private const string DigestChallengeKeepAlive =
        "HTTP/1.1 407 Proxy Authentication Required\r\nProxy-Authenticate: Digest realm=\"r\", nonce=\"abc\", qop=\"auth\"\r\nContent-Length: 0\r\n\r\n";

    private const string BasicChallengeKeepAlive =
        "HTTP/1.1 407 Proxy Authentication Required\r\nProxy-Authenticate: Basic realm=\"r\"\r\nContent-Length: 0\r\n\r\n";

    private const string DigestAndBasicChallengeKeepAlive =
        "HTTP/1.1 407 Proxy Authentication Required\r\nProxy-Authenticate: Digest realm=\"r\", nonce=\"abc\", qop=\"auth\"\r\nProxy-Authenticate: Basic realm=\"r\"\r\nContent-Length: 0\r\n\r\n";

    private const string ForbiddenReplyKeepAlive = "HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\n\r\n";

    [TestMethod]
    public async Task ConnectAsync_WithProxyAnyAuth_WhenADigestAnswerDrawsA407OfferingBasic_SendsBasicOnTheSameConnectionAndFailsOnTheFinal403()
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(DigestChallengeKeepAlive + BasicChallengeKeepAlive + ForbiddenReplyKeepAlive));
        var (connector, dialer) = CreateAuthenticatingConnector(HttpAuthSchemes.Any, connection);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget);

        Diagnostics.Assert("exit code", CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("CONNECT tunnel failed, response 403", result.ErrorMessage);
        Assert.AreEqual(UnauthenticatedConnect + DigestConnect + BasicConnect, Encoding.Latin1.GetString([.. connection.Written]));
        Assert.HasCount(1, dialer.DialedEndPoints);
    }

    [TestMethod]
    public async Task ConnectAsync_WithProxyAnyAuth_WhenEveryAnswerDrawsA407OfferingBothSchemes_TriesEachSchemeOnceThenFailsWithThe407()
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(DigestAndBasicChallengeKeepAlive + DigestAndBasicChallengeKeepAlive + DigestAndBasicChallengeKeepAlive));
        var (connector, dialer) = CreateAuthenticatingConnector(HttpAuthSchemes.Any, connection);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget);

        Diagnostics.Assert("error message", "CONNECT tunnel failed, response 407", result.ErrorMessage);
        Assert.AreEqual("CONNECT tunnel failed, response 407", result.ErrorMessage);
        Assert.AreEqual(UnauthenticatedConnect + DigestConnect + BasicConnect, Encoding.Latin1.GetString([.. connection.Written]));
        Assert.HasCount(1, dialer.DialedEndPoints);
    }

    [TestMethod]
    public async Task ConnectAsync_WithProxyDigestOnly_WhenTheAnswerDrawsA407OfferingBasic_DoesNotSendBasic()
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(DigestChallengeKeepAlive + BasicChallengeKeepAlive));
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Digest, connection);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget);

        Diagnostics.Assert("error message", "CONNECT tunnel failed, response 407", result.ErrorMessage);
        Assert.AreEqual("CONNECT tunnel failed, response 407", result.ErrorMessage);
        Assert.AreEqual(UnauthenticatedConnect + DigestConnect, Encoding.Latin1.GetString([.. connection.Written]));
    }
}
