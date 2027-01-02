using System.Text;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// STD-377: a <c>407</c> with <c>Connection: close</c> and a body, answered on a new connection, is
/// two connections to curl 8.23.0 (<c>%{num_connects}</c> 2) and its <c>-v</c> says
/// <c>Ignore 3 bytes of response-body</c> before <c>Connect me again please</c>.
/// </summary>
public sealed partial class TcpConnectorTests
{
    private const string DigestChallengeClosingWithBody =
        "HTTP/1.1 407 P\r\nProxy-Authenticate: Digest realm=\"r\", nonce=\"abc\", qop=\"auth\"\r\nConnection: close\r\nContent-Length: 3\r\n\r\nabc";

    [TestMethod]
    public async Task ConnectAsync_AfterAClosing407WithABody_SaysItIgnoresTheBodyBeforeConnectingAgain()
    {
        var events = new RecordingTransferEvents();
        var first = new ScriptedConnection(Encoding.Latin1.GetBytes(DigestChallengeClosingWithBody));
        var second = new ScriptedConnection(Encoding.Latin1.GetBytes(EstablishedReply));
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Digest, first, second);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { Events = events });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        var ignored = events.Transcript.IndexOf("* Ignore 3 bytes of response-body");
        var again = events.Transcript.IndexOf("* Connect me again please");
        Assert.IsGreaterThan(-1, ignored);
        Assert.AreEqual(again - 1, ignored);
    }

    [TestMethod]
    public async Task ConnectAsync_AfterAClosing407_ReportsTheRedialInReconnectCount()
    {
        var first = new ScriptedConnection(Encoding.Latin1.GetBytes(DigestChallengeClosingWithBody));
        var second = new ScriptedConnection(Encoding.Latin1.GetBytes(EstablishedReply));
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Digest, first, second);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget);

        Assert.AreEqual(1, result.ReconnectCount);
    }

    [TestMethod]
    [DataRow(DigestChallengeClosingWithBody, CurlExitCode.CouldntConnect)]
    [DataRow("", CurlExitCode.RecvError)]
    [DataRow("garbage\r\n\r\n", CurlExitCode.WeirdServerReply)]
    public async Task ConnectAsync_RefusedAfterAClosing407_StillReportsTheRedialInReconnectCount(string secondReply, CurlExitCode expectedExit)
    {
        var first = new ScriptedConnection(Encoding.Latin1.GetBytes(DigestChallengeClosingWithBody));
        var second = new ScriptedConnection(Encoding.Latin1.GetBytes(secondReply));
        var third = new ScriptedConnection([]);
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Digest, first, second, third);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget);

        Assert.AreEqual(expectedExit, result.ExitCode);
        Assert.AreEqual(1, result.ReconnectCount);
    }

    [TestMethod]
    public async Task ConnectAsync_WhenNoDialIsRepeated_ReportsNoReconnects()
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(EstablishedReply));
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Basic, connection);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget);

        Assert.AreEqual(0, result.ReconnectCount);
    }
}
