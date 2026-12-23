using System.Net;
using System.Text;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Authentication;

/// <summary>
/// Pins what <see cref="NegotiateHttpAuthenticator" /> does to the connection when its context fails
/// after a token was sent, as curl 8.24.0's <c>http_auth_nego_fail</c> does: it writes
/// <c>Negotiate failed after a token was sent, closing connection</c> after the failure's own line
/// and marks the connection closed (STD-496). The logic is platform-neutral, so each wording is
/// asked for by injecting <c>wordsFailuresAsSspi</c> and every test runs everywhere.
/// </summary>
[TestClass]
public sealed class NegotiateHttpAuthenticatorConnectionClosureTests
{
    private const string SpnegoRejectedLine = "gss_init_sec_context() failed: An unsupported mechanism was requested. SPNEGO failed to negotiate a mechanism. ";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task ContinueAuthorizationAsync_SpnegoRejectsTheMechanismOnLinux_WritesTheGssLineThenTheClosingLineAndClosesTheConnection()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("server challenge", "Negotiate oQcwBaADCgEC");
        diagnostics.Arrange("scripted statuses", "ContinueNeeded, NoMechanism");
        (NegotiateHttpAuthenticator authenticator, string sent, RecordingInfoEvents events, HttpNegotiateConnectionState connection) = await SendFirstTokenAsync(
            wordsAsSspi: false,
            new SecurityContextStep(SecurityContextStatus.NoMechanism, []));

        string? value = await authenticator.ContinueAuthorizationAsync(RequestOn(connection, events), sent, ["Negotiate oQcwBaADCgEC"], CancellationToken.None);

        diagnostics.Act("info lines", string.Join(" | ", events.Info));
        diagnostics.Diff("info lines", SpnegoRejectedLine + " | " + HttpNegotiateConnectionState.FailedAfterTokenLine, string.Join(" | ", events.Info));
        Assert.IsNull(value);
        CollectionAssert.AreEqual(new[] { SpnegoRejectedLine, HttpNegotiateConnectionState.FailedAfterTokenLine }, events.Info);
        Assert.IsTrue(connection.ClosesConnection);
        Assert.AreEqual(HttpNegotiateStage.None, connection.Stage);
    }

    [TestMethod]
    public async Task ContinueAuthorizationAsync_ContextRefusesTheTokenOnWindows_WritesTheSspiLineThenTheClosingLineAndClosesTheConnection()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("server challenge", "Negotiate BA==");
        (NegotiateHttpAuthenticator authenticator, string sent, RecordingInfoEvents events, HttpNegotiateConnectionState connection) = await SendFirstTokenAsync(
            wordsAsSspi: true,
            new SecurityContextStep(SecurityContextStatus.Refused, []));

        await authenticator.ContinueAuthorizationAsync(RequestOn(connection, events), sent, ["Negotiate BA=="], CancellationToken.None);

        diagnostics.Act("info lines", string.Join(" | ", events.Info));
        CollectionAssert.AreEqual(
            new[] { "InitializeSecurityContext failed: SEC_E_LOGON_DENIED (0x8009030c) - The logon attempt failed", HttpNegotiateConnectionState.FailedAfterTokenLine },
            events.Info);
        Assert.IsTrue(connection.ClosesConnection);
    }

    [TestMethod]
    [DataRow("Negotiate =", DisplayName = "Empty challenge message")]
    [DataRow("Negotiate @@@", DisplayName = "Token that is not base64")]
    public async Task ContinueAuthorizationAsync_ChallengeTokenCannotBeRead_ClosesTheConnectionAfterTheFailure(string challenge)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("server challenge", challenge);
        (NegotiateHttpAuthenticator authenticator, string sent, RecordingInfoEvents events, HttpNegotiateConnectionState connection) = await SendFirstTokenAsync(wordsAsSspi: false);

        string? value = await authenticator.ContinueAuthorizationAsync(RequestOn(connection, events), sent, [challenge], CancellationToken.None);

        diagnostics.Act("info lines", string.Join(" | ", events.Info));
        Assert.IsNull(value);
        Assert.AreEqual(HttpNegotiateConnectionState.FailedAfterTokenLine, events.Info[^1]);
        Assert.IsTrue(connection.ClosesConnection);
    }

    [TestMethod]
    public async Task ContinueAuthorizationAsync_BareNegotiateChallenge_LeavesItToTheHttpHandler()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("server challenge", "Negotiate");
        (NegotiateHttpAuthenticator authenticator, string sent, RecordingInfoEvents events, HttpNegotiateConnectionState connection) = await SendFirstTokenAsync(wordsAsSspi: false);

        string? value = await authenticator.ContinueAuthorizationAsync(RequestOn(connection, events), sent, ["Negotiate"], CancellationToken.None);

        diagnostics.Act("info lines", string.Join(" | ", events.Info));
        Assert.IsNull(value);
        Assert.IsEmpty(events.Info);
        Assert.IsFalse(connection.ClosesConnection);
    }

    [TestMethod]
    public async Task ContinueAuthorizationAsync_ContextCompletes_LeavesTheConnectionOpen()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("server challenge", "Negotiate BA==");
        (NegotiateHttpAuthenticator authenticator, string sent, RecordingInfoEvents events, HttpNegotiateConnectionState connection) = await SendFirstTokenAsync(
            wordsAsSspi: false,
            new SecurityContextStep(SecurityContextStatus.Completed, [0x02]));

        string? value = await authenticator.ContinueAuthorizationAsync(RequestOn(connection, events), sent, ["Negotiate BA=="], CancellationToken.None);

        diagnostics.Act("Authorization", value);
        Assert.AreEqual("Negotiate Ag==", value);
        Assert.IsEmpty(events.Info);
        Assert.IsFalse(connection.ClosesConnection);
    }

    [TestMethod]
    [DataRow(SecurityContextStatus.Completed, DisplayName = "The context completes")]
    [DataRow(SecurityContextStatus.ContinueNeeded, DisplayName = "The context still needs a leg")]
    public async Task ContinueAuthorizationAsync_StepMakesNoToken_ClosesTheConnection(SecurityContextStatus status)
    {
        // BL-7076: curl 8.24.0's spnego_gssapi.c fails a step with no output token, so a 401 with the final token closes.
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("scripted status", status);
        (NegotiateHttpAuthenticator authenticator, string sent, RecordingInfoEvents events, HttpNegotiateConnectionState connection) = await SendFirstTokenAsync(
            wordsAsSspi: false,
            new SecurityContextStep(status, []));

        string? value = await authenticator.ContinueAuthorizationAsync(RequestOn(connection, events), sent, ["Negotiate RA=="], CancellationToken.None);

        diagnostics.Act("info lines", string.Join(" | ", events.Info));
        Assert.IsNull(value);
        CollectionAssert.AreEqual(new[] { HttpNegotiateConnectionState.FailedAfterTokenLine }, events.Info);
        Assert.IsTrue(connection.ClosesConnection);
    }

    [TestMethod]
    public async Task ContinueAuthorizationAsync_FinalTokenWithoutACredential_ClosesTheConnectionAndSendsNothing()
    {
        // BL-7076, upstream test4702: --negotiate without -u still reads the 401's token, and answers nothing.
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("server challenge", "Negotiate RA==");
        RecordingInfoEvents events = new();
        HttpNegotiateConnectionState connection = new() { Stage = HttpNegotiateStage.Done };
        ScriptedSecurityContextFactory contexts = new(new ScriptedSecurityContext(
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [0x01]),
            new SecurityContextStep(SecurityContextStatus.Completed, [])));
        RankedHttpAuthenticator authenticator = EngineStyleRankedAuthenticator(contexts);
        HttpAuthRequest request = RequestOn(connection, events) with { Credential = null };
        string? sent = await authenticator.CreateAuthorizationAsync(request, [], CancellationToken.None);

        string? value = await authenticator.ContinueAuthorizationAsync(request, sent!, true, ["Negotiate RA=="], CancellationToken.None);

        diagnostics.Act("info lines", string.Join(" | ", events.Info));
        Assert.IsNull(value);
        CollectionAssert.AreEqual(new[] { HttpNegotiateConnectionState.FailedAfterTokenLine }, events.Info);
        Assert.IsTrue(connection.ClosesConnection);
    }

    private static RankedHttpAuthenticator EngineStyleRankedAuthenticator(ScriptedSecurityContextFactory contexts) =>
        new(
            new BasicAndBearerAuthenticator(Encoding.UTF8),
            new DigestAuthenticator(Encoding.UTF8, () => "cnonce"),
            new NegotiateHttpAuthenticator(contexts, wordsFailuresAsSspi: false),
            new NtlmHttpAuthenticator(contexts, matchesSspiBuild: false));

    [TestMethod]
    public async Task ContinueAuthorizationAsync_FailureOnAConnectionThatKeepsNoState_WritesOnlyTheFailureLine()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("connection", "keeps no Negotiate state");
        RecordingInfoEvents events = new();
        ScriptedSecurityContext context = new(
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [0x01]),
            new SecurityContextStep(SecurityContextStatus.NoMechanism, []));
        NegotiateHttpAuthenticator authenticator = new(new ScriptedSecurityContextFactory(context), wordsFailuresAsSspi: false);
        string? sent = await authenticator.CreateAuthorizationAsync(Request() with { Events = events }, CancellationToken.None);

        await authenticator.ContinueAuthorizationAsync(Request() with { Events = events }, sent!, ["Negotiate BA=="], CancellationToken.None);

        diagnostics.Act("info lines", string.Join(" | ", events.Info));
        CollectionAssert.AreEqual(new[] { SpnegoRejectedLine }, events.Info);
    }

    [TestMethod]
    public async Task ContinueAuthorizationAsync_UnreadableTokenOnAConnectionThatKeepsNoState_ReportsNothing()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("connection", "keeps no Negotiate state");
        RecordingInfoEvents events = new();
        ScriptedSecurityContext context = new(new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [0x01]));
        NegotiateHttpAuthenticator authenticator = new(new ScriptedSecurityContextFactory(context), wordsFailuresAsSspi: false);
        string? sent = await authenticator.CreateAuthorizationAsync(Request() with { Events = events }, CancellationToken.None);

        await authenticator.ContinueAuthorizationAsync(Request() with { Events = events }, sent!, ["Negotiate @@@"], CancellationToken.None);

        diagnostics.Act("info lines", string.Join(" | ", events.Info));
        Assert.IsEmpty(events.Info);
    }

    [TestMethod]
    public async Task CreateAuthorizationAsync_FirstStepFails_DoesNotCloseTheConnectionBecauseNoTokenWasSent()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("scripted status", "NoCredentials on the first step");
        RecordingInfoEvents events = new();
        HttpNegotiateConnectionState connection = new();
        ScriptedSecurityContext context = new(new SecurityContextStep(SecurityContextStatus.NoCredentials, []));

        await new NegotiateHttpAuthenticator(new ScriptedSecurityContextFactory(context), wordsFailuresAsSspi: false).CreateAuthorizationAsync(RequestOn(connection, events), CancellationToken.None);

        diagnostics.Act("info lines", string.Join(" | ", events.Info));
        Assert.DoesNotContain(HttpNegotiateConnectionState.FailedAfterTokenLine, events.Info);
        Assert.IsFalse(connection.ClosesConnection);
    }

    /// <summary>Sends the first token of a context scripted to answer it with <see cref="SecurityContextStatus.ContinueNeeded" /> and then <paramref name="laterSteps" />.</summary>
    private static async Task<(NegotiateHttpAuthenticator Authenticator, string Sent, RecordingInfoEvents Events, HttpNegotiateConnectionState Connection)> SendFirstTokenAsync(bool wordsAsSspi, params SecurityContextStep[] laterSteps)
    {
        RecordingInfoEvents events = new();
        HttpNegotiateConnectionState connection = new() { Stage = HttpNegotiateStage.Done };
        ScriptedSecurityContext context = new([new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [0x01]), .. laterSteps]);
        NegotiateHttpAuthenticator authenticator = new(new ScriptedSecurityContextFactory(context), wordsFailuresAsSspi: wordsAsSspi);
        string? sent = await authenticator.CreateAuthorizationAsync(RequestOn(connection, events), CancellationToken.None);
        return (authenticator, sent!, events, connection);
    }

    private static HttpAuthRequest RequestOn(HttpNegotiateConnectionState connection, RecordingInfoEvents events) =>
        Request() with { Events = events, NegotiateConnection = connection };

    private static HttpAuthRequest Request() =>
        new("GET", CurlUrl.Parse("http://server.example.test/"), "/", new NetworkCredential(string.Empty, string.Empty), null, HttpAuthSchemes.Negotiate, IsProxy: false);
}
