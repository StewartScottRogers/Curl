using System.Net;
using Curl.Authentication;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Engine;

/// <summary>
/// Pins that <see cref="EngineComposition.CreateSaslAuthenticator" /> chooses GSSAPI for a user with a password as the build its
/// contexts stand for does (curl 8.24.0's <c>sasl_choose_krb5</c>, upstream tests 5033 to 5037, BL-6779): the hand-built contexts
/// of the conformance runner stand for the GSS-API build on every platform, the system ones for the platform's own build.
/// </summary>
[TestClass]
public sealed class EngineCompositionSaslGssapiBuildTests
{
    private static readonly string[] OfferedGssapiAndPlain = ["GSSAPI", "PLAIN"];

    /// <summary>Gets or sets the running test's context, which MSTest sets.</summary>
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void CreateSaslAuthenticator_HandBuiltContexts_ChoosePlainOverGssapiForAPasswordOnEveryPlatform()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        ISaslAuthenticator authenticator = EngineComposition.CreateSaslAuthenticator(
            new HandBuiltNtlmSecurityContextFactory(new SystemSecurityContextFactory(), new SystemSecurityContextFactory()));

        string? chosen = authenticator.ChooseMechanism(Request(), OfferedGssapiAndPlain);

        diagnostics.Act("chosen mechanism", chosen);
        diagnostics.Assert("chosen mechanism", "PLAIN", chosen);
        Assert.AreEqual("PLAIN", chosen);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void CreateSaslAuthenticator_SystemContextsOnWindows_ChooseGssapiForAPasswordAsTheSspiBuildDoes()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        string? chosen = EngineComposition.CreateSaslAuthenticator(new SystemSecurityContextFactory()).ChooseMechanism(Request(), OfferedGssapiAndPlain);

        diagnostics.Act("chosen mechanism", chosen);
        diagnostics.Assert("chosen mechanism", "GSSAPI", chosen);
        Assert.AreEqual("GSSAPI", chosen);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public void CreateSaslAuthenticator_SystemContextsOffWindows_ChoosePlainOverGssapiForAPassword()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        string? chosen = EngineComposition.CreateSaslAuthenticator(new SystemSecurityContextFactory()).ChooseMechanism(Request(), OfferedGssapiAndPlain);

        diagnostics.Act("chosen mechanism", chosen);
        diagnostics.Assert("chosen mechanism", "PLAIN", chosen);
        Assert.AreEqual("PLAIN", chosen);
    }

    private static SaslRequest Request() =>
        new(new NetworkCredential("user@curl.test", "secret"), null, null, null, "imap", "mail.curl.test");
}
