using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Authentication;

/// <summary>
/// Pins which SSPI context-request flags each <c>--delegation</c> level reaches on the Windows route
/// (BL-6273). curl 8.23.0's <c>spnego_sspi.c</c> starts from <c>ISC_REQ_CONFIDENTIALITY</c> and, only
/// <c>if(data->set.gssapi_delegation &amp; CURLGSSAPI_DELEGATION_FLAG)</c> (<c>always</c>), adds
/// <c>ISC_REQ_DELEGATE | ISC_REQ_MUTUAL_AUTH</c>; <c>none</c> and <c>policy</c> add neither. SSPI Kerberos
/// and NTLM never read the level.
/// </summary>
[TestClass]
public sealed class SspiNegotiateDelegationTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(SecurityDelegation.None, SecurityDelegation.None, false, DisplayName = "none asks neither")]
    [DataRow(SecurityDelegation.Policy, SecurityDelegation.None, false, DisplayName = "policy asks neither")]
    [DataRow(SecurityDelegation.Always, SecurityDelegation.Always, true, DisplayName = "always asks delegate and mutual")]
    public void Create_WindowsNegotiate_AsksSspiForTheFlagsCurlAsksForTheLevel(SecurityDelegation level, SecurityDelegation expectedDelegation, bool expectedMutual)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("level", level);
        ScriptedSecurityContextFactory system = new(new ScriptedSecurityContext());

        using ISecurityContext context = new RoutingSecurityContextFactory(isWindows: true, system, new ScriptedSecurityContextFactory())
            .Create(new SecurityContextRequest(SecurityMechanism.Negotiate, "HTTP", "web.test.local") { Delegation = level, MutualAuthentication = true });

        SecurityContextRequest asked = system.Requests.Single();
        diagnostics.Act("asked", asked);
        diagnostics.Assert("delegation", expectedDelegation, asked.Delegation);
        Assert.AreEqual(expectedDelegation, asked.Delegation);
        diagnostics.Assert("mutual", expectedMutual, asked.MutualAuthentication);
        Assert.AreEqual(expectedMutual, asked.MutualAuthentication);
    }

    [TestMethod]
    [DataRow(SecurityMechanism.Kerberos, true)]
    [DataRow(SecurityMechanism.Kerberos, false)]
    [DataRow(SecurityMechanism.Ntlm, false)]
    public void Create_WindowsOtherMechanisms_NeverPassDelegationAndKeepTheCallersMutualChoice(SecurityMechanism mechanism, bool mutual)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("mechanism", mechanism);
        ScriptedSecurityContextFactory system = new(new ScriptedSecurityContext());

        using ISecurityContext context = new RoutingSecurityContextFactory(isWindows: true, system, new ScriptedSecurityContextFactory())
            .Create(new SecurityContextRequest(mechanism, "HTTP", "web.test.local") { Delegation = SecurityDelegation.Always, MutualAuthentication = mutual });

        SecurityContextRequest asked = system.Requests.Single();
        diagnostics.Act("asked", asked);
        diagnostics.Assert("delegation", SecurityDelegation.None, asked.Delegation);
        Assert.AreEqual(SecurityDelegation.None, asked.Delegation);
        diagnostics.Assert("mutual", mutual, asked.MutualAuthentication);
        Assert.AreEqual(mutual, asked.MutualAuthentication);
    }
}
