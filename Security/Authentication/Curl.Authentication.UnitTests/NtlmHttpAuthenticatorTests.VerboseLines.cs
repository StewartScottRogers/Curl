using System.Net;
using Curl.Ntlm;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Authentication;

/// <content>
/// Pins the <c>-v</c> lines <see cref="NtlmHttpAuthenticator" /> reports to
/// <see cref="HttpAuthRequest.Events" />, as curl 8.21.0 (Windows, SSPI) and curl 8.18.0
/// (Ubuntu, its own NTLM) wrote them for <c>--ntlm -u u:p -v</c> on 2026-09-30 (BL-848 Notes).
/// </content>
public sealed partial class NtlmHttpAuthenticatorTests
{
    private const string SentType1 = "NTLM " + HandBuiltNtlmSecurityContextTests.CurlType1;

    private const string SentType3 = "NTLM " + HandBuiltNtlmSecurityContextTests.MeasuredType3;

    [TestMethod]
    [DataRow(false, DisplayName = "curl's own NTLM")]
    [DataRow(true, DisplayName = "SSPI")]
    public async Task CreateAuthorizationAsync_BareNtlmAfterType3_ReportsHandshakeRejectedThenProblem(bool matchesSspiBuild)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("matches SSPI build", matchesSspiBuild);
        diagnostics.Arrange("value sent", SentType3);
        diagnostics.Arrange("server challenge", "NTLM");

        List<string> lines = await LinesAsync(new ScriptedSecurityContextFactory(), matchesSspiBuild, SentType3, sentBeforeAnyChallenge: false, "NTLM");

        diagnostics.Act("verbose lines", string.Join(" | ", lines));
        diagnostics.Diff("verbose lines", "NTLM handshake rejected | NTLM authentication problem, ignoring.", string.Join(" | ", lines));
        CollectionAssert.AreEqual(new[] { "NTLM handshake rejected", "NTLM authentication problem, ignoring." }, lines);
    }

    [TestMethod]
    public async Task CreateAuthorizationAsync_BareNtlmAfterType1AnsweringAChallenge_ReportsInternalErrorThenProblem()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("matches SSPI build", true);
        diagnostics.Arrange("value sent", SentType1);
        diagnostics.Arrange("server challenge", "NTLM");

        List<string> lines = await LinesAsync(new ScriptedSecurityContextFactory(), matchesSspiBuild: true, SentType1, sentBeforeAnyChallenge: false, "NTLM");

        diagnostics.Act("verbose lines", string.Join(" | ", lines));
        diagnostics.Diff("verbose lines", "NTLM handshake failure (internal error) | NTLM authentication problem, ignoring.", string.Join(" | ", lines));
        CollectionAssert.AreEqual(new[] { "NTLM handshake failure (internal error)", "NTLM authentication problem, ignoring." }, lines);
    }

    [TestMethod]
    [DataRow("NTLM " + HandBuiltNtlmSecurityContextTests.MeasuredChallenge, DisplayName = "Another Type 2 after Type 3")]
    [DataRow("Basic realm=\"r\"", DisplayName = "No NTLM challenge after Type 3")]
    public async Task CreateAuthorizationAsync_NonBareChallengeAfterType3_ReportsNothing(string challenge)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("value sent", SentType3);
        diagnostics.Arrange("server challenge", challenge);

        List<string> lines = await LinesAsync(new ScriptedSecurityContextFactory(), matchesSspiBuild: false, SentType3, sentBeforeAnyChallenge: false, challenge);

        diagnostics.Act("verbose lines", string.Join(" | ", lines));
        diagnostics.Assert("verbose line count", 0, lines.Count);
        Assert.IsEmpty(lines);
    }

    [TestMethod]
    public async Task CreateAuthorizationAsync_NoNtlmChallengeAfterType1AnsweringAChallenge_ReportsNothing()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("value sent", SentType1);
        diagnostics.Arrange("server challenge", "Basic realm=\"r\"");

        List<string> lines = await LinesAsync(new ScriptedSecurityContextFactory(), matchesSspiBuild: false, SentType1, sentBeforeAnyChallenge: false, "Basic realm=\"r\"");

        diagnostics.Act("verbose lines", string.Join(" | ", lines));
        diagnostics.Assert("verbose line count", 0, lines.Count);
        Assert.IsEmpty(lines);
    }

    [TestMethod]
    public async Task CreateAuthorizationAsync_BareNtlmToType1SentBeforeAnyChallenge_ReportsNothing()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("value sent", SentType1);
        diagnostics.Arrange("sent before any challenge", true);
        diagnostics.Arrange("server challenge", "NTLM");
        diagnostics.Bytes("scripted Type 1", Type1);
        ScriptedSecurityContextFactory contexts = new(new ScriptedSecurityContext(new SecurityContextStep(SecurityContextStatus.ContinueNeeded, Type1)));

        List<string> lines = await LinesAsync(contexts, matchesSspiBuild: false, SentType1, sentBeforeAnyChallenge: true, "NTLM");

        diagnostics.Act("verbose lines", string.Join(" | ", lines));
        diagnostics.Assert("verbose line count", 0, lines.Count);
        Assert.IsEmpty(lines);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "curl's own NTLM")]
    [DataRow(true, DisplayName = "SSPI")]
    public async Task CreateAuthorizationAsync_ChallengeNotBase64_ReportsProblemAlone(bool matchesSspiBuild)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("matches SSPI build", matchesSspiBuild);
        diagnostics.Arrange("value sent", SentType1);
        diagnostics.Arrange("server challenge", "NTLM @@@notbase64");

        List<string> lines = await LinesAsync(new ScriptedSecurityContextFactory(), matchesSspiBuild, SentType1, sentBeforeAnyChallenge: true, "NTLM @@@notbase64");

        diagnostics.Act("verbose lines", string.Join(" | ", lines));
        diagnostics.Diff("verbose lines", "NTLM authentication problem, ignoring.", string.Join(" | ", lines));
        CollectionAssert.AreEqual(new[] { "NTLM authentication problem, ignoring." }, lines);
    }

    [TestMethod]
    public async Task CreateAuthorizationAsync_Type2CurlsOwnNtlmCannotRead_ReportsBadType2ThenProblem()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("value sent", SentType1);
        diagnostics.Arrange("server challenge", Type2Challenge);
        diagnostics.Arrange("scripted statuses", "ContinueNeeded, MalformedToken");
        diagnostics.Bytes("scripted Type 1", Type1);
        ScriptedSecurityContextFactory contexts = new(new ScriptedSecurityContext(
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, Type1),
            new SecurityContextStep(SecurityContextStatus.MalformedToken, [])));

        List<string> lines = await LinesAsync(contexts, matchesSspiBuild: false, SentType1, sentBeforeAnyChallenge: true, Type2Challenge);

        diagnostics.Act("verbose lines", string.Join(" | ", lines));
        diagnostics.Diff("verbose lines", "NTLM handshake failure (bad type-2 message) | NTLM authentication problem, ignoring.", string.Join(" | ", lines));
        CollectionAssert.AreEqual(new[] { "NTLM handshake failure (bad type-2 message)", "NTLM authentication problem, ignoring." }, lines);
    }

    [TestMethod]
    public async Task CreateAuthorizationAsync_Type2Answered_ReportsNothing()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("value sent", SentType1);
        diagnostics.Arrange("server challenge", Type2Challenge);
        diagnostics.Bytes("scripted Type 1", Type1);
        diagnostics.Bytes("scripted Type 3", [1, 2, 3]);
        ScriptedSecurityContextFactory contexts = new(new ScriptedSecurityContext(
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, Type1),
            new SecurityContextStep(SecurityContextStatus.Completed, [1, 2, 3])));

        List<string> lines = await LinesAsync(contexts, matchesSspiBuild: true, SentType1, sentBeforeAnyChallenge: true, Type2Challenge);

        diagnostics.Act("verbose lines", string.Join(" | ", lines));
        diagnostics.Assert("verbose line count", 0, lines.Count);
        Assert.IsEmpty(lines);
    }

    /// <summary>
    /// Measured on Windows: a Type 2 cut short (<c>NTLM TlRMTVNTUAACAAAA</c>) drew
    /// <c>* NTLM handshake failure (type-3 message): Status=0x80090308</c>, an empty line, and
    /// <c>curl: (94) An authentication function returned an error</c>. The other statuses are the
    /// SSPI codes each failure maps to.
    /// </summary>
    [TestMethod]
    [DataRow(SecurityContextStatus.MalformedToken, "0x80090308", DisplayName = "SEC_E_INVALID_TOKEN, measured")]
    [DataRow(SecurityContextStatus.NoCredentials, "0x8009030e", DisplayName = "SEC_E_NO_CREDENTIALS")]
    [DataRow(SecurityContextStatus.NoMechanism, "0x80090302", DisplayName = "SEC_E_UNSUPPORTED_FUNCTION")]
    [DataRow(SecurityContextStatus.Refused, "0x8009030c", DisplayName = "SEC_E_LOGON_DENIED")]
    public async Task CreateAuthorizationAsync_SspiRefusesType2_ReportsType3FailureBeforeExit94(SecurityContextStatus status, string code)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("scripted status", status);
        diagnostics.Arrange("expected code", code);
        diagnostics.Arrange("server challenge", Type2Challenge);
        diagnostics.Bytes("scripted Type 1", Type1);
        ScriptedSecurityContextFactory contexts = new(new ScriptedSecurityContext(
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, Type1),
            new SecurityContextStep(status, [])));
        RecordingInfoEvents events = new();
        NtlmHttpAuthenticator authenticator = new(contexts, matchesSspiBuild: true);

        HttpAuthenticationFailedException failure = await Assert.ThrowsExactlyAsync<HttpAuthenticationFailedException>(
            () => authenticator.CreateAuthorizationAsync(Request(events), SentType1, sentBeforeAnyChallenge: true, [Type2Challenge], CancellationToken.None).AsTask());

        diagnostics.Act("exception", failure.Message);
        diagnostics.Act("verbose lines", string.Join(" | ", events.Info));
        diagnostics.Assert("exit code", CurlExitCode.AuthError, failure.ExitCode);
        diagnostics.Diff("verbose lines", $"NTLM handshake failure (type-3 message): Status={code}\n", string.Join(" | ", events.Info));
        Assert.AreEqual(CurlExitCode.AuthError, failure.ExitCode);
        CollectionAssert.AreEqual(new[] { $"NTLM handshake failure (type-3 message): Status={code}\n" }, events.Info);
    }

    [TestMethod]
    public async Task CreateAuthorizationAsync_Type3TooLargeForCurlsOwnNtlm_ReportsNothingBeforeExit100()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("matches SSPI build", false);
        diagnostics.Arrange("server challenge", Type2Challenge);
        diagnostics.Arrange("scripted statuses", "ContinueNeeded, Refused");
        diagnostics.Bytes("scripted Type 1", Type1);
        ScriptedSecurityContextFactory contexts = new(new ScriptedSecurityContext(
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, Type1),
            new SecurityContextStep(SecurityContextStatus.Refused, [])));
        RecordingInfoEvents events = new();
        NtlmHttpAuthenticator authenticator = new(contexts, matchesSspiBuild: false);

        var failure = await Assert.ThrowsExactlyAsync<HttpAuthenticationFailedException>(
            () => authenticator.CreateAuthorizationAsync(Request(events), SentType1, sentBeforeAnyChallenge: true, [Type2Challenge], CancellationToken.None).AsTask());

        diagnostics.Act("exception", failure.Message);
        diagnostics.Act("verbose lines", string.Join(" | ", events.Info));
        diagnostics.Assert("exit code", CurlExitCode.TooLarge, failure.ExitCode);
        diagnostics.Assert("verbose line count", 0, events.Info.Count);
        Assert.AreEqual(CurlExitCode.TooLarge, failure.ExitCode);
        Assert.IsEmpty(events.Info);
    }

    /// <summary>
    /// Pins curl 8.21.0's own NTLM from its source, <c>lib/vauth/ntlm.c</c> at <c>curl-8_21_0</c>
    /// lines 256-288 and 363-378 (BL-1226): target information past the message end or starting
    /// inside the 48-byte header draws the target info line before the bad type-2 line. Not
    /// measured: the Windows curl reads Type 2 in SSPI, which never writes the first line.
    /// </summary>
    [TestMethod]
    [DataRow(48, 16, 48, DisplayName = "Target info runs past the message end")]
    [DataRow(40, 8, 56, DisplayName = "Target info offset inside the header")]
    public async Task CreateAuthorizationAsync_Type2TargetInfoOutOfRange_ReportsTargetInfoThenBadType2(int offset, int length, int messageLength)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("target info offset", offset);
        diagnostics.Arrange("target info length", length);
        diagnostics.Arrange("message length", messageLength);

        List<string> lines = await LinesAsync(new HandBuiltNtlmContexts(), matchesSspiBuild: false, SentType1, sentBeforeAnyChallenge: true, ChallengeWithTargetInformationAt(offset, length, messageLength));

        string expected = "NTLM handshake failure (bad type-2 message). Target Info Offset Len is set incorrect by the peer | NTLM handshake failure (bad type-2 message) | NTLM authentication problem, ignoring.";
        diagnostics.Act("verbose lines", string.Join(" | ", lines));
        diagnostics.Diff("verbose lines", expected, string.Join(" | ", lines));
        CollectionAssert.AreEqual(
            new[]
            {
                "NTLM handshake failure (bad type-2 message). Target Info Offset Len is set incorrect by the peer",
                "NTLM handshake failure (bad type-2 message)",
                "NTLM authentication problem, ignoring.",
            },
            lines);
    }

    /// <summary>
    /// Pins curl 8.21.0's <c>Curl_auth_decode_ntlm_type2_message</c> (lines 363-368): a Type 2
    /// shorter than 32 bytes or without the signature and type draws only the bad type-2 line.
    /// </summary>
    [TestMethod]
    [DataRow(true, DisplayName = "Shorter than 32 bytes")]
    [DataRow(false, DisplayName = "Wrong signature")]
    public async Task CreateAuthorizationAsync_Type2TooShortOrWrongSignature_ReportsBadType2Alone(bool tooShort)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("too short", tooShort);
        byte[] measured = Convert.FromBase64String(HandBuiltNtlmSecurityContextTests.MeasuredChallenge);
        byte[] challenge = tooShort ? measured[..(NtlmChallengeMessage.MinimumLength - 1)] : measured;
        challenge[0] = tooShort ? challenge[0] : (byte)'X';
        diagnostics.Bytes("server challenge", challenge);

        List<string> lines = await LinesAsync(new HandBuiltNtlmContexts(), matchesSspiBuild: false, SentType1, sentBeforeAnyChallenge: true, "NTLM " + Convert.ToBase64String(challenge));

        diagnostics.Act("verbose lines", string.Join(" | ", lines));
        diagnostics.Diff("verbose lines", "NTLM handshake failure (bad type-2 message) | NTLM authentication problem, ignoring.", string.Join(" | ", lines));
        CollectionAssert.AreEqual(new[] { "NTLM handshake failure (bad type-2 message)", "NTLM authentication problem, ignoring." }, lines);
    }

    [TestMethod]
    public async Task CreateAuthorizationAsync_Type2TargetInfoOutOfRangeWithSspi_ReportsOnlyTheType3Failure()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("matches SSPI build", true);
        diagnostics.Arrange("target info", "offset 48, length 16, message length 48");
        diagnostics.Arrange("scripted statuses", "ContinueNeeded, MalformedToken (SSPI's SEC_E_INVALID_TOKEN)");
        RecordingInfoEvents events = new();
        ScriptedSecurityContextFactory sspi = new(new ScriptedSecurityContext(
            new SecurityContextStep(SecurityContextStatus.ContinueNeeded, Convert.FromBase64String(HandBuiltNtlmSecurityContextTests.CurlType1)),
            new SecurityContextStep(SecurityContextStatus.MalformedToken, [])));
        NtlmHttpAuthenticator authenticator = new(sspi, matchesSspiBuild: true);

        HttpAuthenticationFailedException failure = await Assert.ThrowsExactlyAsync<HttpAuthenticationFailedException>(
            () => authenticator.CreateAuthorizationAsync(Request(events), SentType1, sentBeforeAnyChallenge: true, [ChallengeWithTargetInformationAt(48, 16, 48)], CancellationToken.None).AsTask());

        diagnostics.Act("exception", failure.Message);
        diagnostics.Act("verbose lines", string.Join(" | ", events.Info));
        diagnostics.Assert("exit code", CurlExitCode.AuthError, failure.ExitCode);
        diagnostics.Diff("verbose lines", "NTLM handshake failure (type-3 message): Status=0x80090308\n", string.Join(" | ", events.Info));
        Assert.AreEqual(CurlExitCode.AuthError, failure.ExitCode);
        CollectionAssert.AreEqual(new[] { "NTLM handshake failure (type-3 message): Status=0x80090308\n" }, events.Info);
    }

    /// <summary>
    /// Makes a <paramref name="messageLength" />-byte Type 2 from the measured one's header, asking
    /// for target information of <paramref name="length" /> bytes at <paramref name="offset" />.
    /// </summary>
    private static string ChallengeWithTargetInformationAt(int offset, int length, int messageLength)
    {
        byte[] measured = Convert.FromBase64String(HandBuiltNtlmSecurityContextTests.MeasuredChallenge);
        byte[] challenge = new byte[messageLength];
        measured.AsSpan(0, NtlmChallengeMessage.TargetInformationHeaderLength).CopyTo(challenge);
        uint flags = BitConverter.ToUInt32(challenge, 20) | (uint)NtlmNegotiateFlags.NegotiateTargetInfo;
        BitConverter.TryWriteBytes(challenge.AsSpan(20), flags);
        BitConverter.TryWriteBytes(challenge.AsSpan(40), (ushort)length);
        BitConverter.TryWriteBytes(challenge.AsSpan(42), (ushort)length);
        BitConverter.TryWriteBytes(challenge.AsSpan(44), (uint)offset);
        return "NTLM " + Convert.ToBase64String(challenge);
    }

    private static async Task<List<string>> LinesAsync(ISecurityContextFactory contexts, bool matchesSspiBuild, string sent, bool sentBeforeAnyChallenge, string challenge)
    {
        RecordingInfoEvents events = new();
        await new NtlmHttpAuthenticator(contexts, matchesSspiBuild).CreateAuthorizationAsync(Request(events), sent, sentBeforeAnyChallenge, [challenge], CancellationToken.None);
        return events.Info;
    }

    private static HttpAuthRequest Request(ITransferEvents events) =>
        new("GET", CurlUrl.Parse("http://127.0.0.1:18526/x"), "/x", new NetworkCredential("u", "p"), null, HttpAuthSchemes.Ntlm, IsProxy: false) { Events = events };
}
