using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// STD-227: a refused CONNECT whose <c>407</c> draws curl's <c>authproblem</c> (the challenge
/// offers the Basic or Digest scheme the CONNECT already sent) ends under <c>-f</c> with the
/// generic exit 22 text (measured with curl 8.22.0, BL-6024 Notes, ADR-1465).
/// </summary>
public sealed partial class TcpConnectorTests
{
    [TestMethod]
    public async Task ConnectAsync_BasicRefusedByABasicChallenge_EndsWithTheGenericExit22Text()
    {
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Basic, new ScriptedConnection(Encoding.Latin1.GetBytes(BasicChallengeClosing)));

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { FailsOnHttpErrorStatus = true });

        Assert.AreEqual(407, result.ProxyConnectResponseCode);
        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("HTTP response code said error", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ConnectAsync_RefusedWith403_EndsWithExit22NamingTheStatus()
    {
        var (connector, _) = CreateAuthenticatingConnector(
            HttpAuthSchemes.Basic,
            new ScriptedConnection(Encoding.Latin1.GetBytes("HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\nConnection: close\r\n\r\n")));

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { FailsOnHttpErrorStatus = true });

        Assert.AreEqual(403, result.ProxyConnectResponseCode);
        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("The requested URL returned error: 403", result.ErrorMessage);
    }

    [TestMethod]
    [DataRow("403 Forbidden", true, "The requested URL returned error: 403", DisplayName = "-f, 403")]
    [DataRow("407 Proxy Authentication Required", true, "The requested URL returned error: 407", DisplayName = "-f, 407 with no challenge")]
    [DataRow("302 Found", true, "CONNECT tunnel failed, response 302", DisplayName = "-f, 302")]
    [DataRow("400 Bad Request", true, "The requested URL returned error: 400", DisplayName = "-f, 400 (the boundary)")]
    [DataRow("399 Edge", true, "CONNECT tunnel failed, response 399", DisplayName = "-f, 399 (just below the boundary)")]
    [DataRow("403 Forbidden", false, "CONNECT tunnel failed, response 403", DisplayName = "no -f, 403")]
    public async Task ConnectAsync_RefusedConnect_ReportsCurlsLineAfterTheReplyHead(string status, bool failsOnHttpErrorStatus, string expected)
    {
        var events = new RecordingTransferEvents();
        var (connector, _) = CreateAuthenticatingConnector(
            HttpAuthSchemes.Basic,
            new ScriptedConnection(Encoding.Latin1.GetBytes($"HTTP/1.1 {status}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n")));

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { Events = events, FailsOnHttpErrorStatus = failsOnHttpErrorStatus });

        Assert.AreEqual(expected.StartsWith("CONNECT", StringComparison.Ordinal) ? CurlExitCode.CouldntConnect : CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual(expected, result.ErrorMessage);
        Assert.AreEqual("* " + expected, events.Transcript[^1]);
    }

    [TestMethod]
    public async Task ConnectAsync_FailsOnHttpErrorStatusAndAuthenticationProblem_ReportsNoLineAfterTheReplyHead()
    {
        var events = new RecordingTransferEvents();
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Basic, new ScriptedConnection(Encoding.Latin1.GetBytes(BasicChallengeClosing)));

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { Events = events, FailsOnHttpErrorStatus = true });

        Assert.AreEqual("HTTP response code said error", result.ErrorMessage);
        CollectionAssert.Contains(events.Info, "Basic authentication problem, ignoring.");
        Assert.IsFalse(events.Info.Any(line => line.StartsWith("CONNECT tunnel failed", StringComparison.Ordinal) || line.StartsWith("The requested URL", StringComparison.Ordinal)));
        Assert.IsFalse(events.Transcript[^1].StartsWith('*'));
    }

    [TestMethod]
    [DataRow(407, "Basic realm=\"p\"", "Basic YTpi", true, DisplayName = "Basic sent, Basic offered")]
    [DataRow(407, "Digest realm=\"p\", nonce=\"n\"", "Digest username=\"a\"", true, DisplayName = "Digest sent, Digest offered")]
    [DataRow(407, "Digest realm=\"p\", nonce=\"n\", stale=true", "Digest username=\"a\"", false, DisplayName = "Digest sent, nonce stale")]
    [DataRow(407, "Digest realm=\"p\", nonce=\"n\"", "Basic YTpi", false, DisplayName = "Basic sent, only Digest offered")]
    [DataRow(407, "Basic realm=\"p\"", null, false, DisplayName = "nothing sent")]
    [DataRow(407, "Basic realm=\"p\"", "NTLM TlRMTVNTUAAB", false, DisplayName = "NTLM sent, only Basic offered")]
    [DataRow(407, "NTLM", "NTLM TlRMTVNTUAAB", true, DisplayName = "NTLM sent, bare NTLM offered")]
    [DataRow(407, "Basic realm=\"p\", ntlm", "NTLM TlRMTVNTUAAB", true, DisplayName = "NTLM sent, bare NTLM second in the list")]
    [DataRow(407, "NTLM TlRMTVNTUAAC", "NTLM TlRMTVNTUAAB", false, DisplayName = "NTLM sent, a Type 2 offered")]
    [DataRow(407, "NTLM", "Basic YTpi", false, DisplayName = "Basic sent, only NTLM offered")]
    [DataRow(407, "NTLM", null, false, DisplayName = "nothing sent, NTLM offered")]
    [DataRow(403, "Basic realm=\"p\"", "Basic YTpi", false, DisplayName = "403")]
    public void DrawsAuthenticationProblem_IsCurlsAuthProblem(int statusCode, string challenge, string? authorization, bool expected)
    {
        Assert.AreEqual(expected, ConnectTunnelVerboseLines.DrawsAuthenticationProblem(statusCode, [challenge], authorization));
    }

    [TestMethod]
    [DataRow("Digest realm=\"p\", nonce=\"n\"", true, DisplayName = "Digest offered")]
    [DataRow("Digest realm=\"p\", nonce=\"n\", stale=true", false, DisplayName = "Digest offered, nonce stale")]
    [DataRow("NTLM", false, DisplayName = "NTLM offered")]
    public void DrawsAuthenticationProblem_BasicSentWhileADigestNonceIsHeld_IsCurlsAuthProblem(string challenge, bool expected)
    {
        Assert.AreEqual(expected, ConnectTunnelVerboseLines.DrawsAuthenticationProblem(407, [challenge], "Basic YTpi", holdsDigestNonce: true));
    }

    [TestMethod]
    public void DrawsAuthenticationProblem_NoChallenge_IsFalse()
    {
        Assert.IsFalse(ConnectTunnelVerboseLines.DrawsAuthenticationProblem(407, [], "Basic YTpi"));
    }
}
