using Curl.Api.Options.Http;
using Curl.Api.Options.Network;
using Curl.Api.Options.Proxy;
using Curl.Api.Options.Tls;
using Curl.Authentication;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins <c>CURLAUTH_ONLY</c> on <c>CURLOPT_SOCKS5_AUTH</c> (curl 8.23.0, test1742 to test1745): the SOCKS5 greeting
/// requires authentication, and a connection opened without it is no connection a transfer that requires it reuses.
/// </summary>
[TestClass]
public sealed class Socks5AuthenticationRequiredTests
{
    [TestMethod]
    public void Of_WithOnlyAndBasic_RequiresAuthenticationAndAllowsBasic()
    {
        var options = Socks5AuthenticationMapping.Of(Proxy(Socks5Authentication.Basic | Socks5Authentication.Only), new NegotiateOptions(null, null, SecurityDelegation.None), null, false);

        Assert.IsTrue(options.RequiresAuthentication);
        Assert.IsTrue(options.AllowUserNameAndPassword);
        Assert.IsFalse(options.AllowGssapi);
    }

    [TestMethod]
    public void Of_WithoutOnly_DoesNotRequireAuthentication()
    {
        var options = Socks5AuthenticationMapping.Of(Proxy(Socks5Authentication.Basic | Socks5Authentication.GssApi), new NegotiateOptions(null, null, SecurityDelegation.None), null, false);

        Assert.IsFalse(options.RequiresAuthentication);
    }

    [TestMethod]
    public void Of_GroupsDifferingInOnly_AreNotEqualSettings() =>
        Assert.AreNotEqual(
            Settings(Socks5Authentication.Basic | Socks5Authentication.GssApi),
            Settings(Socks5Authentication.Basic | Socks5Authentication.Only));

    [TestMethod]
    public void Of_GroupsWithOnlyAndDifferentMethods_AreEqualSettings() =>
        Assert.AreEqual(
            Settings(Socks5Authentication.Basic | Socks5Authentication.Only),
            Settings(Socks5Authentication.GssApi | Socks5Authentication.Only));

    private static EasyProxyOptions Proxy(Socks5Authentication methods) => new() { Socks5Authentication = methods };

    private static OptionGroupConnectionSettings Settings(Socks5Authentication methods) =>
        OptionGroupConnectionSettings.Of(new EngineToolOptions(false, false, null, null), new EasyNetworkOptions(), new EasyTlsOptions(), new EasyHttpOptions(), Proxy(methods));
}
