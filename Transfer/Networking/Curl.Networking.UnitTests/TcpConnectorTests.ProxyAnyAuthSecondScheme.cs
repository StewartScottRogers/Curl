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
    public async Task ConnectAsync_WithProxyAnyAuth_WhenTheDigestAnswerDrawsA407OfferingBothSchemes_FailsWithThe407WithoutTryingBasic()
    {
        // curl 8.24.0 gives up once the scheme it sent is offered again, whatever else is offered (measured, BL-7549 Notes).
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(DigestAndBasicChallengeKeepAlive + DigestAndBasicChallengeKeepAlive));
        var (connector, dialer) = CreateAuthenticatingConnector(HttpAuthSchemes.Any, connection);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget);

        Diagnostics.Assert("exit code", CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Diagnostics.Assert("error message", "CONNECT tunnel failed, response 407", result.ErrorMessage);
        Assert.AreEqual("CONNECT tunnel failed, response 407", result.ErrorMessage);
        Assert.AreEqual(UnauthenticatedConnect + DigestConnect, Encoding.Latin1.GetString([.. connection.Written]));
        Assert.HasCount(1, dialer.DialedEndPoints);
    }

    // Each letter is one 407: d Digest, s Digest with stale=true, b Basic, a both, Basic first; then the tunnel opens.
    [TestMethod]
    [DataRow("dbs", "none Digest Basic Digest", true, "", DisplayName = "Digest, Basic, stale Digest")]
    [DataRow("dbd", "none Digest Basic", false, "Digest", DisplayName = "Digest, Basic, Digest")]
    [DataRow("bdb", "none Basic Digest Basic", true, "", DisplayName = "Basic, Digest, Basic")]
    [DataRow("dbsb", "none Digest Basic Digest Basic", true, "", DisplayName = "Digest, Basic, stale Digest, Basic")]
    [DataRow("dba", "none Digest Basic", false, "Basic Digest", DisplayName = "Digest, Basic, both")]
    public async Task ConnectAsync_WithProxyAnyAuth_WhenTheProxyChangesItsScheme_FollowsItUntilItRefusesAHeldNonce(string refusals, string sent, bool opens, string problems)
    {
        foreach (var closes in (bool[])[false, true])
        {
            var events = new RecordingTransferEvents();
            string[] replies = [.. refusals.Select((letter, index) => RefusalOffering(letter, index, closes)), EstablishedReply];
            ScriptedConnection[] connections = closes
                ? [.. replies.Select(reply => new ScriptedConnection(Encoding.Latin1.GetBytes(reply)))]
                : [new ScriptedConnection(Encoding.Latin1.GetBytes(string.Concat(replies)))];
            var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Any, connections);

            var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { Events = events });

            var written = Encoding.Latin1.GetString([.. connections.SelectMany(connection => connection.Written)]);
            Assert.AreEqual(sent, string.Join(' ', written.Split("CONNECT ").Skip(1).Select(SchemeOfConnect)));
            Assert.AreEqual(opens ? CurlExitCode.Ok : CurlExitCode.CouldntConnect, result.ExitCode);
            Assert.AreEqual(problems, string.Join(' ', events.Info.Where(line => line.EndsWith(" authentication problem, ignoring.", StringComparison.Ordinal)).Select(line => line.Split(' ')[0])));
        }
    }

    private static string RefusalOffering(char letter, int index, bool closes)
    {
        var digest = $"Proxy-Authenticate: Digest realm=\"r\", nonce=\"n{index}\", qop=\"auth\"{(letter == 's' ? ", stale=true" : string.Empty)}\r\n";
        const string Basic = "Proxy-Authenticate: Basic realm=\"r\"\r\n";
        var offered = letter switch { 'b' => Basic, 'a' => Basic + digest, _ => digest };
        return $"HTTP/1.1 407 X\r\n{offered}Content-Length: 0\r\n{(closes ? "Connection: close\r\n" : string.Empty)}\r\n";
    }

    private static string SchemeOfConnect(string request)
    {
        const string Field = "Proxy-Authorization: ";
        var at = request.IndexOf(Field, StringComparison.Ordinal);
        return at < 0 ? "none" : request[(at + Field.Length)..].Split(' ')[0];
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
