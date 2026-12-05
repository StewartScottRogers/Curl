using System.Net;
using System.Text;
using Curl.Kerberos;
using Curl.Ntlm;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Authentication;

/// <summary>
/// Pins what SASL NTLM does when Windows SSPI cannot build the Type 3 message (BL-6230,
/// fitness finding STD-270): curl 8.23.0 writes <c>NTLM handshake failure (type-3 message):
/// Status=0x...</c> and ends the transfer with exit 94, where it had answered with exit 67.
/// </summary>
[TestClass]
public sealed class SecurityContextSaslExchangeType3FailureTests
{
    private static readonly Encoding Windows1252 = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

    private static readonly byte[] Type1 = Convert.FromBase64String("TlRMTVNTUAABAAAAB4IIogAAAAAAAAAAAAAAAAAAAAAKAPRlAAAADw==");

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(SecurityContextStatus.MalformedToken, "NTLM handshake failure (type-3 message): Status=0x80090308\n", DisplayName = "Invalid token: 0x80090308")]
    [DataRow(SecurityContextStatus.NoCredentials, "NTLM handshake failure (type-3 message): Status=0x8009030e\n", DisplayName = "No credentials: 0x8009030e")]
    [DataRow(SecurityContextStatus.Refused, "NTLM handshake failure (type-3 message): Status=0x8009030c\n", DisplayName = "Refused: 0x8009030c")]
    public async Task RespondAsync_SspiCannotBuildType3_FailsWithExit94AndTheHandshakeLine(SecurityContextStatus status, string expectedLine)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("step status", status);
        ScriptedSecurityContext context = new(new(SecurityContextStatus.ContinueNeeded, Type1), new(status, []));
        ISaslExchange exchange = new SaslAuthenticator(Windows1252, new ScriptedSecurityContextFactory(context)) { WordsGssapiFailuresAsSspi = true }
            .Begin("NTLM", Request());
        await exchange.GetInitialResponseAsync(CancellationToken.None);

        SaslAuthenticationFailedException failure = await Assert.ThrowsExactlyAsync<SaslAuthenticationFailedException>(
            async () => await exchange.RespondAsync("type-2"u8.ToArray(), CancellationToken.None));

        diagnostics.Act("exit code", failure.ExitCode);
        diagnostics.Act("message", failure.Message);
        diagnostics.Act("info line", failure.InfoLine);
        diagnostics.Assert("exit code", CurlExitCode.AuthError, failure.ExitCode);
        diagnostics.Assert("message", "An authentication function returned an error", failure.Message);
        diagnostics.Assert("info line", expectedLine, failure.InfoLine);
        Assert.AreEqual(CurlExitCode.AuthError, failure.ExitCode);
        Assert.AreEqual("An authentication function returned an error", failure.Message);
        Assert.AreEqual(expectedLine, failure.InfoLine);
        Assert.IsTrue(context.IsDisposed);
    }

    [TestMethod]
    public async Task RespondAsync_CurlsOwnNtlmCannotReadType2_AnswersNullWithoutFailing()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        SecurityContextRequest contextRequest = new(SecurityMechanism.Ntlm, "smtp", "127.0.0.1") { UserName = "u", Password = "p" };
        HandBuiltNtlmSecurityContext context = new(contextRequest, new NtlmChallengeAnswerer(
            new FixedTimeProvider(HandBuiltNtlmSecurityContextTests.MeasuredTime),
            new FixedNtlmRandomSource(HandBuiltNtlmSecurityContextTests.MeasuredClientChallenge)));
        SecurityContextSaslExchange exchange = new("NTLM", context, securityLayerAuthorizationIdentity: null, wordsFailuresAsSspi: true);
        await exchange.GetInitialResponseAsync(CancellationToken.None);

        byte[]? answer = await exchange.RespondAsync("bad"u8.ToArray(), CancellationToken.None);

        diagnostics.Act("answer", answer);
        diagnostics.Assert("answer", null, answer);
        Assert.IsNull(answer);
    }

    private static SaslRequest Request() =>
        new(new NetworkCredential("u", "p"), AuthorizationIdentity: null, BearerToken: null, RequiredMechanism: null, "smtp", "127.0.0.1");
}
