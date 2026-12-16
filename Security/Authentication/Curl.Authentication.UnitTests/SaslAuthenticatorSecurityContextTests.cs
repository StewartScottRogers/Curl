using System.Net;
using System.Net.Security;
using System.Text;
using Curl.Kerberos;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Authentication;

/// <summary>
/// Pins <see cref="SaslAuthenticator" />'s GSSAPI (BL-538, ADR-0184): where it ranks, when curl 8.24.0's
/// GSS-API build chooses it for a user with a password (BL-6743), the context it asks for, RFC 4752's GSSAPI
/// exchange with its security-layer message, which cannot be measured without a KDC, and that NTLM is neither
/// chosen nor built, as curl 8.24.0 dropped it from SASL (BL-6743).
/// </summary>
[TestClass]
public sealed class SaslAuthenticatorSecurityContextTests
{
    private const string Host = "127.0.0.1";

    public TestContext TestContext { get; set; } = null!;

    private static readonly Encoding Windows1252 = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

    private static readonly byte[] KerberosToken = [0x60, 0x01, 0x02];

    private static readonly string[] AllEight =
        ["EXTERNAL", "GSSAPI", "DIGEST-MD5", "CRAM-MD5", "OAUTHBEARER", "XOAUTH2", "LOGIN", "PLAIN"];

    [TestMethod]
    [DataRow(@"DOMAIN\u", "GSSAPI", DisplayName = @"-u DOMAIN\u:p: GSSAPI")]
    [DataRow("DOMAIN/u", "GSSAPI", DisplayName = "-u DOMAIN/u:p: GSSAPI")]
    [DataRow("u@REALM", "GSSAPI", DisplayName = "-u u@REALM:p: GSSAPI")]
    [DataRow("", "GSSAPI", DisplayName = "-u :p, the default credentials: GSSAPI")]
    [DataRow("u", "DIGEST-MD5", DisplayName = "-u u:p, no domain: DIGEST-MD5")]
    [DataRow(@"\u", "DIGEST-MD5", DisplayName = @"-u \u:p, separator first: DIGEST-MD5")]
    [DataRow("u@", "DIGEST-MD5", DisplayName = "-u u@:p, separator last: DIGEST-MD5")]
    public void ChooseMechanism_WithSecurityContexts_PicksGssapiOnlyForADomainUser(string user, string expected)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("user", user);
        diagnostics.Arrange("password", "p");
        diagnostics.Arrange("offered", string.Join(",", AllEight));

        string? chosen = Authenticator(new ScriptedSecurityContextFactory(), sspiBuild: true).ChooseMechanism(Request(new NetworkCredential(user, "p")), AllEight);

        diagnostics.Act("chosen mechanism", chosen);
        diagnostics.Assert("mechanism", expected, chosen);
        Assert.AreEqual(expected, chosen);
    }

    [TestMethod]
    [DataRow(new[] { "NTLM", "OAUTHBEARER", "XOAUTH2", "LOGIN", "PLAIN" }, "PLAIN", DisplayName = "Without the MD5 mechanisms: NTLM is passed over for PLAIN")]
    [DataRow(new[] { "CRAM-MD5", "NTLM", "PLAIN" }, "CRAM-MD5", DisplayName = "CRAM-MD5 ranks above PLAIN, NTLM unknown")]
    [DataRow(new[] { "NTLM" }, null, DisplayName = "NTLM alone: nothing is chosen")]
    [DataRow(new[] { "GSSAPI", "NTLM", "PLAIN" }, "PLAIN", DisplayName = "GSSAPI without a domain user, NTLM unknown: PLAIN")]
    [DataRow(new[] { "GSSAPI", "PLAIN" }, "PLAIN", DisplayName = "GSSAPI without a domain user: PLAIN")]
    public void ChooseMechanism_WithSecurityContexts_RanksMechanismsAsCurl(string[] offered, string? expected)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("offered", string.Join(",", offered));
        diagnostics.Arrange("credential", "u:p");

        string? chosen = Authenticator(new ScriptedSecurityContextFactory()).ChooseMechanism(Request(new NetworkCredential("u", "p")), offered);

        diagnostics.Act("chosen mechanism", chosen);
        diagnostics.Assert("mechanism", expected, chosen);
        Assert.AreEqual(expected, chosen);
    }

    // curl 8.24.0 sasl_choose_krb5, upstream tests 5033 to 5037: off Windows (no USE_WINDOWS_SSPI) GSSAPI is not chosen
    // for a user with a password unless GSSAPI is the one mechanism preferred; an empty password allows it, and the
    // Windows (SSPI) build chooses it whatever the password.
    [TestMethod]
    [DataRow(false, "p", null, "DIGEST-MD5", DisplayName = "GSS-API build, password, no AUTH= option: DIGEST-MD5 (test5037)")]
    [DataRow(false, "p", "*", "DIGEST-MD5", DisplayName = "GSS-API build, password, AUTH=*: DIGEST-MD5 (test5033, 5036)")]
    [DataRow(false, "p", "GSSAPI", "GSSAPI", DisplayName = "GSS-API build, password, AUTH=GSSAPI alone: GSSAPI (test5034)")]
    [DataRow(false, "p", "gssapi", "GSSAPI", DisplayName = "GSS-API build, password, AUTH=gssapi alone: GSSAPI")]
    [DataRow(false, "", null, "GSSAPI", DisplayName = "GSS-API build, empty password: GSSAPI (test5035)")]
    [DataRow(true, "p", null, "GSSAPI", DisplayName = "SSPI build, password, no AUTH= option: GSSAPI")]
    [DataRow(true, "p", "*", "GSSAPI", DisplayName = "SSPI build, password, AUTH=*: GSSAPI")]
    public void ChooseMechanism_DomainUserWithAPassword_ChoosesGssapiAsCurl8240Does(bool sspiBuild, string password, string? requiredMechanism, string expected)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("sspi build", sspiBuild);
        diagnostics.Arrange("password", password);
        diagnostics.Arrange("required mechanism", requiredMechanism);
        SaslRequest request = Request(new NetworkCredential("user@curl.test", password)) with { RequiredMechanism = requiredMechanism };

        string? chosen = Authenticator(new ScriptedSecurityContextFactory(), sspiBuild).ChooseMechanism(request, ["GSSAPI", "DIGEST-MD5", "PLAIN"]);

        diagnostics.Act("chosen mechanism", chosen);
        diagnostics.Assert("mechanism", expected, chosen);
        Assert.AreEqual(expected, chosen);
    }

    [TestMethod]
    public void ChooseMechanism_NtlmIsTheOnlyOneOffered_ChoosesNothingWhateverTheRequiredMechanism()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("offered", "NTLM");
        SaslRequest request = Request(new NetworkCredential("u", "p")) with { RequiredMechanism = "NTLM" };

        string? chosen = Authenticator(new ScriptedSecurityContextFactory()).ChooseMechanism(request, ["NTLM"]);

        diagnostics.Act("chosen mechanism", chosen);
        diagnostics.Assert("mechanism", null, chosen);
        Assert.IsNull(chosen);
    }

    [TestMethod]
    [DataRow("u", "", null, DisplayName = "-u u: no domain")]
    [DataRow("u", "NETDOM", "NETDOM", DisplayName = "The credential's own domain")]
    [DataRow(@"DOM\u", "NETDOM", "DOM", DisplayName = "The domain in the user name wins")]
    public void Begin_GssapiUserWithoutDomain_AsksForTheCredentialsDomain(string user, string domain, string? expected)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("user", user);
        diagnostics.Arrange("domain", domain);
        ScriptedSecurityContextFactory factory = new(new ScriptedSecurityContext());

        Authenticator(factory).Begin("GSSAPI", Request(new NetworkCredential(user, "p", domain)));

        diagnostics.Act("requested domain", factory.Requests.Single().Domain);
        diagnostics.Assert("domain", expected, factory.Requests.Single().Domain);
        Assert.AreEqual(expected, factory.Requests.Single().Domain);
    }

    [TestMethod]
    [DataRow(true, DisplayName = "-u :p")]
    [DataRow(false, DisplayName = "No credential")]
    public void Begin_GssapiEmptyUser_AsksForTheDefaultCredentials(bool hasCredential)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("has credential", hasCredential);
        ScriptedSecurityContextFactory factory = new(new ScriptedSecurityContext());

        Authenticator(factory).Begin("GSSAPI", Request(hasCredential ? new NetworkCredential(string.Empty, "p") : null));

        diagnostics.Act("user name", factory.Requests.Single().UserName);
        diagnostics.Assert("user name", null, factory.Requests.Single().UserName);
        Assert.IsNull(factory.Requests.Single().UserName);
        Assert.IsNull(factory.Requests.Single().Domain);
    }

    [TestMethod]
    public void Begin_NtlmWithSecurityContexts_Throws()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("mechanism", "NTLM");
        ScriptedSecurityContextFactory factory = new();

        ArgumentException exception = Assert.ThrowsExactly<ArgumentException>(
            () => Authenticator(factory).Begin("NTLM", Request(new NetworkCredential("u", "p"))));

        diagnostics.Act("exception message", exception.Message);
        diagnostics.Assert("param name", "mechanism", exception.ParamName!);
        Assert.AreEqual("mechanism", exception.ParamName);
        Assert.IsEmpty(factory.Requests);
    }

    [TestMethod]
    [DataRow(null, "tok", DisplayName = "A token and no user: OAUTHBEARER")]
    [DataRow(@"DOMAIN\u", "tok", DisplayName = "A domain user and a token: OAUTHBEARER")]
    public void ChooseMechanism_BearerToken_SkipsGssapiAndNtlm(string? user, string token)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("user", user);
        diagnostics.Arrange("bearer token", token);
        NetworkCredential? credential = user is null ? null : new NetworkCredential(user, "p");

        string? chosen = Authenticator(new ScriptedSecurityContextFactory()).ChooseMechanism(Request(credential, bearerToken: token), AllEight);

        diagnostics.Act("chosen mechanism", chosen);
        diagnostics.Assert("mechanism", "OAUTHBEARER", chosen);
        Assert.AreEqual("OAUTHBEARER", chosen);
    }

    [TestMethod]
    public void ChooseMechanism_NoCredential_SkipsGssapiAndNtlm()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("offered", "GSSAPI,NTLM");
        diagnostics.Arrange("credential", "none");

        string? chosen = Authenticator(new ScriptedSecurityContextFactory()).ChooseMechanism(Request(null), ["GSSAPI", "NTLM"]);

        diagnostics.Act("chosen mechanism", chosen);
        diagnostics.Assert("mechanism", null, chosen);
        Assert.IsNull(chosen);
    }

    [TestMethod]
    public void ChooseMechanism_WithoutSecurityContexts_TreatsGssapiAndNtlmAsNotOffered()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("offered", "GSSAPI,NTLM");
        diagnostics.Arrange("credential", @"DOMAIN\u:p");

        string? chosen = new SaslAuthenticator(Windows1252).ChooseMechanism(Request(new NetworkCredential(@"DOMAIN\u", "p")), ["GSSAPI", "NTLM"]);

        diagnostics.Act("chosen mechanism", chosen);
        diagnostics.Assert("mechanism", null, chosen);
        Assert.IsNull(chosen);
    }

    [TestMethod]
    [DataRow("GSSAPI")]
    [DataRow("NTLM")]
    public void Begin_WithoutSecurityContexts_Throws(string mechanism)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("mechanism", mechanism);
        diagnostics.Arrange("credential", "u:p");

        ArgumentException exception = Assert.ThrowsExactly<ArgumentException>(
            () => new SaslAuthenticator(Windows1252).Begin(mechanism, Request(new NetworkCredential("u", "p"))));

        diagnostics.Act("exception message", exception.Message);
        diagnostics.Assert("param name", "mechanism", exception.ParamName!);
        Assert.AreEqual("mechanism", exception.ParamName);
    }

    [TestMethod]
    public void Begin_CramMd5WithSecurityContexts_MakesNoContext()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("mechanism", "CRAM-MD5");
        diagnostics.Arrange("credential", "u:p");
        ScriptedSecurityContextFactory factory = new();

        ISaslExchange exchange = Authenticator(factory).Begin("CRAM-MD5", Request(new NetworkCredential("u", "p")));

        diagnostics.Act("exchange mechanism", exchange.Mechanism);
        diagnostics.Act("context requests", factory.Requests.Count);
        diagnostics.Assert("mechanism", "CRAM-MD5", exchange.Mechanism);
        Assert.AreEqual("CRAM-MD5", exchange.Mechanism);
        Assert.IsEmpty(factory.Requests);
    }

    [TestMethod]
    [DataRow("GSSAPI", @"DOMAIN\u", DisplayName = "GSSAPI, no first token (measured with no KDC)")]
    public async Task Begin_NoCredentialsForTheFirstToken_FailsWithExit94(string mechanism, string user)
    {
        // Measured 2026-09-29: curl 8.21.0 ends with (94) whatever it has sent (BL-856).
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("mechanism", mechanism);
        diagnostics.Arrange("credential", user + ":p");
        ScriptedSecurityContext context = new(new SecurityContextStep(SecurityContextStatus.NoCredentials, []));
        ISaslExchange exchange = Authenticator(new ScriptedSecurityContextFactory(context)).Begin(mechanism, Request(new NetworkCredential(user, "p")));

        SaslAuthenticationFailedException failure = await Assert.ThrowsExactlyAsync<SaslAuthenticationFailedException>(
            async () => await exchange.GetInitialResponseAsync(CancellationToken.None));

        diagnostics.Act("exit code", failure.ExitCode);
        diagnostics.Act("exception message", failure.Message);
        diagnostics.Assert("exit code", CurlExitCode.AuthError, failure.ExitCode);
        diagnostics.Assert("message", "An authentication function returned an error", failure.Message);
        Assert.AreEqual(CurlExitCode.AuthError, failure.ExitCode);
        Assert.AreEqual("An authentication function returned an error", failure.Message);
        Assert.IsTrue(context.IsDisposed);
        Assert.IsNull(await exchange.RespondAsync("challenge"u8.ToArray(), CancellationToken.None));
    }

    [TestMethod]
    [DataRow(null, new byte[] { (byte)'S', 0x01, 0x00, 0x00, 0x00 }, DisplayName = "No --sasl-authzid: no layer, size 0")]
    [DataRow("z", new byte[] { (byte)'S', 0x01, 0x00, 0x00, 0x00, (byte)'z' }, DisplayName = "--sasl-authzid z: no layer, size 0, z")]
    public async Task Begin_GssapiWithMutualAuthentication_SendsTheTokenAnEmptyAnswerAndTheSecurityLayer(string? authorizationIdentity, byte[] expected)
    {
        // RFC 4752: AUTH GSSAPI <token>, 334 <AP-REP>, (empty), 334 <wrapped offer>, <wrapped choice>, 235.
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("mechanism", "gssapi");
        diagnostics.Arrange("credential", @"EXAMPLE\alice:pw");
        diagnostics.Arrange("authorization identity", authorizationIdentity);
        diagnostics.Bytes("scripted Kerberos token", KerberosToken);
        diagnostics.Bytes("wrapped offer", WrappedOffer(0x07, 0x00, 0x10, 0x00));
        ScriptedSecurityContext context = new(new(SecurityContextStatus.ContinueNeeded, KerberosToken), new(SecurityContextStatus.Completed, []));
        ScriptedSecurityContextFactory factory = new(context);
        ISaslExchange exchange = Authenticator(factory).Begin("gssapi", Request(new NetworkCredential(@"EXAMPLE\alice", "pw"), authorizationIdentity));

        byte[]? initial = await exchange.GetInitialResponseAsync(CancellationToken.None);
        byte[]? empty = await exchange.RespondAsync("AP-REP"u8.ToArray(), CancellationToken.None);
        context.IsCompleted = true;
        byte[]? choice = await exchange.RespondAsync(WrappedOffer(0x07, 0x00, 0x10, 0x00), CancellationToken.None);

        diagnostics.Act("exchange mechanism", exchange.Mechanism);
        diagnostics.Bytes("initial response", initial);
        diagnostics.Bytes("empty answer", empty);
        diagnostics.Bytes("security layer choice", choice);
        diagnostics.Assert("mechanism", "GSSAPI", exchange.Mechanism);
        diagnostics.Diff("initial response", KerberosToken, initial);
        diagnostics.Diff("empty answer", Array.Empty<byte>(), empty);
        diagnostics.Diff("security layer choice", expected, choice);
        Assert.AreEqual("GSSAPI", exchange.Mechanism);
        CollectionAssert.AreEqual(KerberosToken, initial);
        CollectionAssert.AreEqual(Array.Empty<byte>(), empty);
        CollectionAssert.AreEqual(expected, choice);
        Assert.IsTrue(context.IsDisposed);
        Assert.IsNull(await exchange.RespondAsync(WrappedOffer(0x01, 0, 0, 0), CancellationToken.None));
        Assert.AreEqual(
            new SecurityContextRequest(SecurityMechanism.Kerberos, "smtp", Host) { UserName = "alice", Password = "pw", Domain = "EXAMPLE", MessageProtection = ProtectionLevel.None },
            factory.Requests.Single());
    }

    [TestMethod]
    [DataRow(SecurityDelegation.None, DisplayName = "--delegation none")]
    [DataRow(SecurityDelegation.Policy, DisplayName = "--delegation policy")]
    [DataRow(SecurityDelegation.Always, DisplayName = "--delegation always")]
    public void Begin_Gssapi_AsksTheContextForTheDelegationLevel(SecurityDelegation delegation)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("delegation", delegation);
        diagnostics.Arrange("credential", @"EXAMPLE\alice:pw");
        ScriptedSecurityContextFactory factory = new(new ScriptedSecurityContext());
        SaslAuthenticator authenticator = new(Windows1252, factory) { GssapiDelegation = delegation };

        authenticator.Begin("GSSAPI", Request(new NetworkCredential(@"EXAMPLE\alice", "pw")));

        diagnostics.Act("requested delegation", factory.Requests.Single().Delegation);
        diagnostics.Act("requested mechanism", factory.Requests.Single().Mechanism);
        diagnostics.Assert("delegation", delegation, factory.Requests.Single().Delegation);
        diagnostics.Assert("mechanism", SecurityMechanism.Kerberos, factory.Requests.Single().Mechanism);
        Assert.AreEqual(delegation, factory.Requests.Single().Delegation);
        Assert.AreEqual(SecurityMechanism.Kerberos, factory.Requests.Single().Mechanism);
    }

    [TestMethod]
    public async Task Begin_GssapiCompletedOnTheFirstToken_AnswersTheOfferNext()
    {
        ScriptedSecurityContext context = new(new SecurityContextStep(SecurityContextStatus.Completed, KerberosToken)) { IsCompleted = true };
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("mechanism", "GSSAPI");
        diagnostics.Arrange("credential", "(default credentials)");
        diagnostics.Bytes("scripted Kerberos token", KerberosToken);
        diagnostics.Bytes("wrapped offer", WrappedOffer(0x01, 0xFF, 0xFF, 0xFF));
        ISaslExchange exchange = Authenticator(new ScriptedSecurityContextFactory(context)).Begin("GSSAPI", Request(new NetworkCredential("", "")));

        await exchange.GetInitialResponseAsync(CancellationToken.None);
        byte[]? choice = await exchange.RespondAsync(WrappedOffer(0x01, 0xFF, 0xFF, 0xFF), CancellationToken.None);

        diagnostics.Bytes("security layer choice", choice);
        diagnostics.Diff("security layer choice", new byte[] { (byte)'S', 0x01, 0, 0, 0 }, choice);
        diagnostics.Act("choice length", choice!.Length);
        CollectionAssert.AreEqual(new byte[] { (byte)'S', 0x01, 0, 0, 0 }, choice);
    }

    [TestMethod]
    [DataRow(true, new byte[] { (byte)'X', 0x06, 0x00, 0x10, 0x00 }, false, "GSSAPI handshake failure (invalid security layer)", DisplayName = "SSPI: only integrity and confidentiality offered")]
    [DataRow(true, new byte[] { (byte)'X', 0x02, 0x00, 0x00, 0x00 }, false, "GSSAPI handshake failure (invalid security layer)", DisplayName = "SSPI: 0x02 offered")]
    [DataRow(true, new byte[] { (byte)'X', 0x01, 0x00, 0x10 }, false, "GSSAPI handshake failure (invalid security data)", DisplayName = "SSPI: three bytes")]
    [DataRow(true, new byte[] { (byte)'X', 0x01, 0x00, 0x10, 0x00, 0x00 }, false, "GSSAPI handshake failure (invalid security data)", DisplayName = "SSPI: five bytes")]
    [DataRow(true, new byte[0], false, "GSSAPI handshake failure (empty security message)", DisplayName = "SSPI: empty")]
    [DataRow(true, new byte[] { (byte)'X', 0x01, 0x00, 0x10, 0x00 }, true, "GSSAPI handshake failure (decryption failed)", DisplayName = "SSPI: does not unwrap")]
    [DataRow(false, new byte[] { (byte)'X', 0x02, 0x00, 0x00, 0x00 }, false, "GSSAPI handshake failure (invalid security layer)", DisplayName = "GSS-API: 0x02 offered")]
    [DataRow(false, new byte[] { (byte)'X', 0x01, 0x00, 0x10 }, false, "GSSAPI handshake failure (invalid security data)", DisplayName = "GSS-API: three bytes")]
    [DataRow(false, new byte[0], false, "GSSAPI handshake failure (empty security message)", DisplayName = "GSS-API: empty")]
    [DataRow(false, new byte[] { (byte)'X', 0x01, 0x00, 0x10, 0x00 }, true, "gss_unwrap() failed: ", DisplayName = "GSS-API: does not unwrap")]
    public async Task Begin_GssapiOfferCurlRefuses_AnswersNullWithCurlsCancelLine(bool wordsFailuresAsSspi, byte[] wrappedOffer, bool unwrapFails, string expectedReason)
    {
        // curl 8.21.0's Curl_auth_create_gssapi_security_message: an infof line, then a cancel (BL-1336).
        ScriptedSecurityContext context = new(new SecurityContextStep(SecurityContextStatus.Completed, KerberosToken)) { IsCompleted = true, UnwrapFails = unwrapFails };
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("mechanism", "GSSAPI");
        diagnostics.Arrange("words failures as SSPI", wordsFailuresAsSspi);
        diagnostics.Arrange("unwrap fails", unwrapFails);
        diagnostics.Bytes("scripted Kerberos token", KerberosToken);
        diagnostics.Bytes("wrapped offer", wrappedOffer);
        ISaslExchange exchange = new SaslAuthenticator(Windows1252, new ScriptedSecurityContextFactory(context)) { WordsGssapiFailuresAsSspi = wordsFailuresAsSspi }
            .Begin("GSSAPI", Request(new NetworkCredential("", "")));
        await exchange.GetInitialResponseAsync(CancellationToken.None);
        Assert.IsNull(exchange.CancelReason);

        byte[]? answer = await exchange.RespondAsync(wrappedOffer, CancellationToken.None);

        diagnostics.Act("answer", answer);
        diagnostics.Act("cancel reason", exchange.CancelReason);
        diagnostics.Assert("cancel reason", expectedReason, exchange.CancelReason);
        Assert.IsNull(answer);
        Assert.AreEqual(expectedReason, exchange.CancelReason);
        Assert.IsTrue(context.IsDisposed);
    }

    [TestMethod]
    [DataRow(true, DisplayName = "SSPI wording")]
    [DataRow(false, DisplayName = "GSS-API wording")]
    public async Task Begin_GssapiGoodOffer_AnswersTheWrappedChoiceAndLeavesCancelReasonNull(bool wordsFailuresAsSspi)
    {
        ScriptedSecurityContext context = new(new SecurityContextStep(SecurityContextStatus.Completed, KerberosToken)) { IsCompleted = true };
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("mechanism", "GSSAPI");
        diagnostics.Arrange("words failures as SSPI", wordsFailuresAsSspi);
        diagnostics.Arrange("authorization identity", "z");
        diagnostics.Bytes("scripted Kerberos token", KerberosToken);
        diagnostics.Bytes("wrapped offer", WrappedOffer(0x01, 0, 0x10, 0));
        ISaslExchange exchange = new SaslAuthenticator(Windows1252, new ScriptedSecurityContextFactory(context)) { WordsGssapiFailuresAsSspi = wordsFailuresAsSspi }
            .Begin("GSSAPI", Request(new NetworkCredential("", ""), "z"));
        await exchange.GetInitialResponseAsync(CancellationToken.None);

        byte[]? choice = await exchange.RespondAsync(WrappedOffer(0x01, 0, 0x10, 0), CancellationToken.None);

        diagnostics.Bytes("security layer choice", choice);
        diagnostics.Act("cancel reason", exchange.CancelReason);
        diagnostics.Diff("security layer choice", new byte[] { (byte)'S', 0x01, 0, 0, 0, (byte)'z' }, choice);
        CollectionAssert.AreEqual(new byte[] { (byte)'S', 0x01, 0, 0, 0, (byte)'z' }, choice);
        Assert.IsNull(exchange.CancelReason);
    }

    [TestMethod]
    public async Task Begin_GssapiApReplyRefused_AnswersNull()
    {
        ScriptedSecurityContext context = new(new(SecurityContextStatus.ContinueNeeded, KerberosToken), new(SecurityContextStatus.Refused, []));
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("mechanism", "GSSAPI");
        diagnostics.Arrange("credential", "(default credentials)");
        diagnostics.Bytes("scripted Kerberos token", KerberosToken);
        diagnostics.Bytes("server AP-REP", "bad"u8);
        ISaslExchange exchange = Authenticator(new ScriptedSecurityContextFactory(context)).Begin("GSSAPI", Request(new NetworkCredential("", "")));
        await exchange.GetInitialResponseAsync(CancellationToken.None);

        byte[]? answer = await exchange.RespondAsync("bad"u8.ToArray(), CancellationToken.None);

        diagnostics.Act("answer", answer);
        diagnostics.Bytes("answer", answer);
        diagnostics.Act("cancel reason", exchange.CancelReason);
        diagnostics.Assert("cancel reason", null, exchange.CancelReason);
        Assert.IsNull(answer);
        Assert.IsNull(exchange.CancelReason, "A refused context token fails the transfer with exit 67, not a cancel.");
        Assert.IsNull(await exchange.RespondAsync(WrappedOffer(0x01, 0, 0, 0), CancellationToken.None));
    }

    [TestMethod]
    public async Task Begin_GssapiOnTheHandBuiltKerberos_AsksNoMutualAuthenticationAndAnswersTheOfferNext()
    {
        // The hand-built route, as off Windows without a system GSS-API: a ticket for service/host
        // from the in-memory KDC and RFC 4121 wrap tokens both ways. curl's SASL passes
        // mutual_auth FALSE (curl_sasl.c), so the AP-REQ asks no AP-REP and the server's next
        // message is the wrapped offer. The KDC issues tickets for HTTP/server.example.test only,
        // so --service-name HTTP names it.
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("mechanism", "GSSAPI");
        diagnostics.Arrange("service", "HTTP");
        diagnostics.Arrange("host", "server.example.test");
        diagnostics.Arrange("authorization identity", "z");
        FakeKdc kdc = new();
        FakeGssAcceptor acceptor = new(KerberosEncryptionType.Aes256CtsHmacSha196);
        ISaslExchange exchange = Authenticator(HandBuiltSecurityContextFactoryTests.Factory(kdc))
            .Begin("GSSAPI", Request(new NetworkCredential("", ""), "z") with { ServiceName = "HTTP", Host = "server.example.test" });

        acceptor.Accept((await exchange.GetInitialResponseAsync(CancellationToken.None))!);
        byte[]? answer = await exchange.RespondAsync(acceptor.Rfc4121Wrap([0x07, 0x00, 0x10, 0x00], acceptor.InitiatorSequence, encrypt: true), CancellationToken.None);

        (byte[] message, _, bool encrypted) = acceptor.Rfc4121Unwrap(answer!);
        diagnostics.Bytes("wrapped answer", answer);
        diagnostics.Bytes("unwrapped message", message);
        diagnostics.Act("encrypted", encrypted);
        diagnostics.Assert("ticket service name", "HTTP/server.example.test", string.Join("/", kdc.Requests.Single().Body.ServerName!.Components.ToArray()));
        diagnostics.Diff("unwrapped message", new byte[] { 0x01, 0x00, 0x00, 0x00, (byte)'z' }, message);
        diagnostics.Assert("ap-options", KerberosApOptions.None, acceptor.Request!.Options);
        Assert.AreEqual(KerberosApOptions.None, acceptor.Request.Options);
        CollectionAssert.AreEqual(new[] { "HTTP", "server.example.test" }, kdc.Requests.Single().Body.ServerName!.Components.ToArray());
        CollectionAssert.AreEqual(new byte[] { 0x01, 0x00, 0x00, 0x00, (byte)'z' }, message);
        Assert.IsFalse(encrypted, "curl wraps its choice without encryption.");
    }

    // ScriptedSecurityContext unwraps by dropping the first byte.
    private static byte[] WrappedOffer(params byte[] offer) => [(byte)'X', .. offer];

    private static SaslAuthenticator Authenticator(ISecurityContextFactory factory, bool sspiBuild = false) =>
        new(Windows1252, factory) { WordsGssapiFailuresAsSspi = sspiBuild };

    private static SaslRequest Request(NetworkCredential? credential, string? authorizationIdentity = null, string? bearerToken = null) =>
        new(credential, authorizationIdentity, bearerToken, RequiredMechanism: null, "smtp", Host);
}
