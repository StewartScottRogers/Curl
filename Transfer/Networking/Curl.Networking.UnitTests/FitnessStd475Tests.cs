using System.Text;
using Curl.Networking.Fakes;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// STD-475: curl 8.24.0 skips the body of a <c>407</c> only when it offers again the scheme the CONNECT
/// sent, its "authentication problem", and exits 7 at once; it reads the body of any other <c>407</c>
/// it does not answer (measured, BL-7003 Notes, ADR-1718).
/// </summary>
public sealed partial class TcpConnectorTests
{
    private const string BasicAgain = "Basic realm=\"p\"";

    private const string DigestOnly = "Digest realm=\"p\", nonce=\"n\", qop=\"auth\"";

    [TestMethod]
    [DataRow("Transfer-Encoding: chunked\r\n\r\n5\r\nhello\r\n", true, DisplayName = "endless chunks")]
    [DataRow("Transfer-Encoding: chunked\r\n\r\n5\r\nhel", false, DisplayName = "a chunk cut short")]
    [DataRow("Transfer-Encoding: chunked\r\n\r\nzz\r\nhello\r\n", false, DisplayName = "a bad chunk size")]
    [DataRow("Content-Length: 1000\r\n\r\nabc", true, DisplayName = "an endless Content-Length body")]
    [DataRow("Content-Length: 1000\r\n\r\nabc", false, DisplayName = "a Content-Length body cut short")]
    public async Task ConnectAsync_WhenA407OffersTheSentSchemeAgain_GivesUpWithoutReadingItsBody(string framingAndBody, bool staysOpen)
    {
        var events = new RecordingTransferEvents();
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Basic, RefusalConnection(BasicAgain, framingAndBody, staysOpen));

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { Events = events });

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("CONNECT tunnel failed, response 407", result.ErrorMessage);
        Assert.AreEqual(407, result.ProxyConnectResponseCode);
        Assert.IsTrue(result.IsProxyAuthenticationProblem);
        Assert.IsFalse(events.Info.Any(line => line.StartsWith("Ignore ", StringComparison.Ordinal)));
    }

    [TestMethod]
    [DataRow(DigestOnly, "Transfer-Encoding: chunked\r\n\r\n5\r\nhello\r\n", DisplayName = "another scheme, chunked")]
    [DataRow(DigestOnly, "Content-Length: 1000\r\n\r\nabc", DisplayName = "another scheme, Content-Length")]
    [DataRow(null, "Transfer-Encoding: chunked\r\n\r\n5\r\nhello\r\n", DisplayName = "no scheme, chunked")]
    [DataRow(null, "Content-Length: 1000\r\n\r\nabc", DisplayName = "no scheme, Content-Length")]
    public async Task ConnectAsync_WhenA407DoesNotOfferTheSentScheme_ReadsItsBodyUntilTheCancellation(string? challenge, string framingAndBody)
    {
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Basic, RefusalConnection(challenge, framingAndBody, staysOpen: true));

        var canceled = await Assert.ThrowsAsync<OperationCanceledException>(async () => await ConnectLoggedAsync(connector, AuthenticatingTarget));

        Assert.AreEqual(407, ConnectResult.CarriedBy(canceled)?.ProxyConnectResponseCode);
    }

    [TestMethod]
    [DataRow("Transfer-Encoding: chunked\r\n\r\nzz\r\n", DisplayName = "a bad chunk size")]
    [DataRow("Content-Length: 1000\r\n\r\nabc", DisplayName = "a Content-Length body cut short")]
    public async Task ConnectAsync_WhenA407DoesNotOfferTheSentSchemeAndItsBodyIsBroken_FailsWithExit56(string framingAndBody)
    {
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Basic, RefusalConnection(DigestOnly, framingAndBody, staysOpen: false));

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(407, result.ProxyConnectResponseCode);
    }

    [TestMethod]
    public async Task ConnectAsync_WithProxyNtlm_WhenTheSecondType1DrawsABareNtlm_GivesUpWithoutReadingTheBody()
    {
        // Measured with curl 8.22.0 (Schannel) --proxy-ntlm: the second Type 1 drawing a bare NTLM is
        // "NTLM handshake failure (internal error)", and an endless chunked body is not read: exit 7 at once.
        var events = new RecordingTransferEvents();
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(NtlmRejection + RefusalOf("NTLM", "Transfer-Encoding: chunked\r\n\r\n5\r\nhello\r\n")))
        {
            ExceptionAfterScript = new OperationCanceledException(),
        };
        var type1 = new SecurityContextStep(SecurityContextStatus.ContinueNeeded, Convert.FromBase64String(TunnelNtlmType1));
        var (connector, _) = CreateTokenConnector(HttpAuthSchemes.Ntlm, new ScriptedTokenSource(type1, type1), matchesSspiBuild: false, connection);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget with { Events = events });

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.IsTrue(result.IsProxyAuthenticationProblem);
        CollectionAssert.Contains(events.Info, "NTLM handshake failure (internal error)");
        CollectionAssert.DoesNotContain(events.Info, "Ignore chunked response-body");
    }

    [TestMethod]
    public async Task ConnectAsync_WithProxyNtlm_WhenTheType3DrawsABareNtlm_GivesUpWithoutReadingTheBody()
    {
        // Not measured: read in curl 8.22.0's source, whose auth_ntlm sets authproblem for "NTLM handshake rejected" too.
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(NtlmChallenge + RefusalOf("NTLM", "Transfer-Encoding: chunked\r\n\r\n5\r\nhello\r\n")))
        {
            ExceptionAfterScript = new OperationCanceledException(),
        };
        var (connector, _) = CreateTokenConnector(HttpAuthSchemes.Ntlm, NtlmTunnelTokens(), matchesSspiBuild: false, connection);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.IsTrue(result.IsProxyAuthenticationProblem);
    }

    private static ScriptedConnection RefusalConnection(string? challenge, string framingAndBody, bool staysOpen) =>
        new(Encoding.Latin1.GetBytes(RefusalOf(challenge, framingAndBody))) { ExceptionAfterScript = staysOpen ? new OperationCanceledException() : null };

    private static string RefusalOf(string? challenge, string framingAndBody) =>
        "HTTP/1.1 407 P\r\n" + (challenge is null ? string.Empty : $"Proxy-Authenticate: {challenge}\r\n") + framingAndBody;
}
