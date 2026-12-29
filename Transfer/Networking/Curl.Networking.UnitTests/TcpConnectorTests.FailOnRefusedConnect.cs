using System.Text;

using Curl.Networking.Fakes;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// What <see cref="TcpConnector" /> ends a CONNECT refused with 400 or above with under <c>-f</c>
/// (<see cref="ConnectTarget.FailsOnHttpErrorStatus" />, BL-7588, ADR-2035): exit 22 for a reply it read whole, and the
/// reply's own exit code for one that is broken or cut short. Measured with curl 8.24.0 on Windows and Linux over
/// <c>http</c>, <c>https</c>, <c>ftp</c>, <c>ws</c> and <c>imap</c>.
/// </summary>
public sealed partial class TcpConnectorTests
{
    private const string EmptyBasicChallenge = "HTTP/1.1 407 Auth\r\nProxy-Authenticate: Basic realm=\"r\"\r\nContent-Length: 0\r\n\r\n";

    [TestMethod]
    [DataRow("HTTP/1.1 403 No\r\nA: 1\r\nB", CurlExitCode.RecvError, "Proxy CONNECT aborted", DisplayName = "cut short")]
    [DataRow("HTTP/1.1 403 No\r\nA: \0\r\n\r\n", CurlExitCode.WeirdServerReply, "NUL byte in header", DisplayName = "a NUL byte")]
    [DataRow("HTTP/1.1 403 No\r\nA: b\rc\r\n\r\n", CurlExitCode.WeirdServerReply, "Carriage return found in header", DisplayName = "a stray carriage return")]
    [DataRow("HTTP/1.1 403 No\r\nContent-Length: 0\r\n\r\n", CurlExitCode.HttpReturnedError, "The requested URL returned error: 403", DisplayName = "whole")]
    [DataRow("HTTP/1.1 403 No\r\nContent-Length: 50\r\n\r\nshort", CurlExitCode.HttpReturnedError, "The requested URL returned error: 403", DisplayName = "whole, its body cut short")]
    public async Task ConnectAsync_FailsOnHttpErrorStatusAndTheProxyAnswers403_EndsWith22OnlyForAReplyReadWhole(string reply, CurlExitCode exitCode, string message)
    {
        var connector = CreateProxyConnector(new ScriptedConnection(Encoding.Latin1.GetBytes(reply)), new FakeTlsProvider());

        var result = await ConnectLoggedAsync(connector, PlainTarget with { FailsOnHttpErrorStatus = true });

        AssertFailedConnect(result, exitCode, message, statusCode: 403);
    }

    [TestMethod]
    [DataRow(true, CurlExitCode.BadFunctionArgument, "Invalid response header", DisplayName = "http, https and ws")]
    [DataRow(false, CurlExitCode.HttpReturnedError, "The requested URL returned error: 403", DisplayName = "ftp and imap skip the line")]
    public async Task ConnectAsync_FailsOnHttpErrorStatusAndA403HoldsALineWithoutAColon_KeepsExit43WhereCurlRefusesTheLine(bool speaksHttp, CurlExitCode exitCode, string message)
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes("HTTP/1.1 403 No\r\nbad\r\nContent-Length: 0\r\n\r\n"));

        var result = await ConnectLoggedAsync(CreateProxyConnector(connection, new FakeTlsProvider()), PlainTarget with { FailsOnHttpErrorStatus = true, SpeaksHttp = speaksHttp });

        AssertFailedConnect(result, exitCode, message, statusCode: 403);
    }

    [TestMethod]
    [DataRow("HTT", CurlExitCode.RecvError, "Proxy CONNECT aborted", 407, DisplayName = "cut short in its first line")]
    [DataRow("", CurlExitCode.RecvError, "Proxy CONNECT aborted", 407, DisplayName = "closed without a reply")]
    [DataRow("HTTP/1.1 403 No\r\nB", CurlExitCode.RecvError, "Proxy CONNECT aborted", 403, DisplayName = "a 403 cut short")]
    [DataRow("HTTP/1.1 200 O\0K\r\n\r\n", CurlExitCode.WeirdServerReply, "NUL byte in header", 407, DisplayName = "a NUL byte")]
    [DataRow("HTTP/2 200 OK\r\n\r\n", CurlExitCode.WeirdServerReply, "Invalid response header", 407, DisplayName = "no HTTP/1.x status line")]
    [DataRow("HTTP/1.1 403 No\r\nContent-Length: 0\r\n\r\n", CurlExitCode.HttpReturnedError, "The requested URL returned error: 403", 403, DisplayName = "a whole 403")]
    [DataRow(EmptyBasicChallenge, CurlExitCode.HttpReturnedError, "HTTP response code said error", 407, DisplayName = "the same challenge again")]
    public async Task ConnectAsync_FailsOnHttpErrorStatusAndA407IsAnswered_EndsAsTheSecondReplyDoes(string secondReply, CurlExitCode exitCode, string message, int statusCode)
    {
        var (connector, _) = CreateAuthenticatingConnector(
            HttpAuthSchemes.Basic | HttpAuthSchemes.Digest,
            new ScriptedConnection(Encoding.Latin1.GetBytes(EmptyBasicChallenge + secondReply)));

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { FailsOnHttpErrorStatus = true });

        AssertFailedConnect(result, exitCode, message, statusCode);
    }

    [TestMethod]
    public async Task ConnectAsync_FailsOnHttpErrorStatusAndA407sBodyIsMalformed_KeepsExit56()
    {
        var connection = RefusalConnection(DigestOnly, "Transfer-Encoding: chunked\r\n\r\nzz\r\n", staysOpen: false);
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Basic, connection);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { FailsOnHttpErrorStatus = true });

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(407, result.ProxyConnectResponseCode);
    }

    [TestMethod]
    public async Task ConnectAsync_FailsOnHttpErrorStatusAndSspiRefusesTheProxysToken_IsExit22WithTheSspiFailuresText()
    {
        var tokens = new ScriptedTokenSource(
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1, 2, 3]),
            new SecurityContextStep(SecurityContextStatus.NoMechanism, []));

        var (result, _, _) = await ConnectWithRefusedNegotiateTokenAsync(tokens, "Negotiate oQcwBaADCgEC", fails: true);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.StartsWith("InitializeSecurityContext failed: ", result.ErrorMessage);
    }

    private void AssertFailedConnect(ConnectResult result, CurlExitCode exitCode, string message, int statusCode)
    {
        Diagnostics.Assert("exit code", exitCode, result.ExitCode);
        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        Assert.AreEqual(statusCode, result.ProxyConnectResponseCode);
    }
}
