using System.Net.Security;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Authentication;

/// <summary>
/// Pins how <see cref="SecurityContextRequest.MutualAuthentication" /> reaches each route
/// (BL-6219, fitness finding STD-259): off Windows the system GSS-API asks
/// <c>GSS_C_MUTUAL_FLAG</c> when HTTP Negotiate or SOCKS5 asks it, as curl's
/// <c>Curl_gss_init_sec_context</c> does; on Windows SSPI Negotiate asks it only with <c>--delegation always</c> (BL-6273), as curl's
/// <c>spnego_sspi.c</c> asks <c>ISC_REQ_MUTUAL_AUTH</c> only with delegation, while SSPI Kerberos
/// (SOCKS5, <c>socks_sspi.c</c>) keeps it.
/// </summary>
[TestClass]
public sealed class MutualAuthenticationRequestTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void OptionsFor_MutualAuthentication_RequiresItOfTheSystemContextExactlyWhenAsked(bool asked)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("mutual authentication asked", asked);

        NegotiateAuthenticationClientOptions options = SystemSecurityContextFactory.OptionsFor(
            new SecurityContextRequest(SecurityMechanism.Negotiate, "HTTP", "web.test.local") { MutualAuthentication = asked });

        diagnostics.Act("require mutual authentication", options.RequireMutualAuthentication);
        diagnostics.Assert("require mutual authentication", asked, options.RequireMutualAuthentication);
        Assert.AreEqual(asked, options.RequireMutualAuthentication);
    }

    [TestMethod]
    [DataRow(false, SecurityMechanism.Negotiate, true, true, DisplayName = "Linux Negotiate keeps it")]
    [DataRow(false, SecurityMechanism.Kerberos, false, false, DisplayName = "Linux SASL Kerberos asks none")]
    [DataRow(true, SecurityMechanism.Negotiate, true, false, DisplayName = "Windows SSPI Negotiate without delegation drops it")]
    [DataRow(true, SecurityMechanism.Kerberos, true, true, DisplayName = "Windows SSPI Kerberos keeps it")]
    [DataRow(true, SecurityMechanism.Kerberos, false, false, DisplayName = "Windows SSPI SASL Kerberos asks none")]
    public void Create_MutualAuthentication_ReachesTheSystemContextAsCurlAsksIt(bool isWindows, SecurityMechanism mechanism, bool asked, bool expected)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("windows", isWindows);
        diagnostics.Arrange("mechanism", mechanism);
        diagnostics.Arrange("mutual authentication asked", asked);
        ScriptedSecurityContextFactory system = new(new ScriptedSecurityContext());
        RoutingSecurityContextFactory router = new(isWindows, system, new ScriptedSecurityContextFactory());

        using ISecurityContext context = router.Create(new SecurityContextRequest(mechanism, "HTTP", "web.test.local") { MutualAuthentication = asked });

        bool passed = system.Requests.Single().MutualAuthentication;
        diagnostics.Act("mutual authentication passed", passed);
        diagnostics.Assert("mutual authentication passed", expected, passed);
        Assert.AreEqual(expected, passed);
    }
}
