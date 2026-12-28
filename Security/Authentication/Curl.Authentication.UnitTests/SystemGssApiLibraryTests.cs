using Curl.Protocol.Abstractions;

namespace Curl.Authentication;

// BL-7526: off Windows without libgssapi_krb5 the hand-built route answers Negotiate by itself.
[TestClass]
public sealed class SystemGssApiLibraryTests
{
    [TestMethod]
    [DataRow(false, false, true)]
    [DataRow(true, false, false)]
    [DataRow(true, true, true)]
    public void IsLoadable_AsksTheLoaderOnLinuxOnly(bool isLinux, bool loads, bool expected) =>
        Assert.AreEqual(expected, SystemGssApiLibrary.IsLoadable(isLinux, _ => loads));

    [TestMethod]
    public void TryLoad_ALibraryThatIsNotThere_IsFalse() => Assert.IsFalse(SystemGssApiLibrary.TryLoad("libcurl-no-such-library.so.0"));

    [TestMethod]
    [DataRow(SecurityDelegation.None)]
    [DataRow(SecurityDelegation.Policy)]
    public void Create_WithoutASystemGssApi_UsesTheHandBuiltRouteAlone(SecurityDelegation delegation)
    {
        ScriptedSecurityContext handBuilt = new(new SecurityContextStep(SecurityContextStatus.NoCredentials, []));
        RoutingSecurityContextFactory factory = new(isWindows: false, new ScriptedSecurityContextFactory(), new ScriptedSecurityContextFactory(handBuilt), hasSystemGssApi: false);

        ISecurityContext context = factory.Create(new SecurityContextRequest(SecurityMechanism.Negotiate, "HTTP", "server.example.test") { Delegation = delegation });

        Assert.AreSame(handBuilt, context);
    }
}
