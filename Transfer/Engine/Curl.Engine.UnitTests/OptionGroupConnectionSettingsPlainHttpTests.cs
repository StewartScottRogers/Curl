using Curl.Api.Options.Http;
using Curl.Api.Options.Network;
using Curl.Api.Options.Proxy;
using Curl.Api.Options.Tls;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins that an option group's TLS options are compared only for a connection that uses TLS, so
/// <c>URL --next -k URL</c> reuses a cleartext HTTP connection as curl 8.23.0 does, and that
/// <c>--ssl-reqd</c> bars every pooled connection for a cleartext HTTP target (BL-6236).
/// </summary>
[TestClass]
public sealed class OptionGroupConnectionSettingsPlainHttpTests
{
    private static readonly ConnectTarget Plain = new("origin.example", 80, false) { PoolScheme = "http" };
    private static readonly ConnectTarget Secure = new("origin.example", 443, true) { PoolScheme = "https" };

    [TestMethod]
    public void ComparedFor_PlainTargetAndOtherOriginTlsOptions_AreEqual() =>
        Assert.AreEqual(SettingsOf(Insecure()).ComparedFor(Plain), SettingsOf(new EasyTlsOptions()).ComparedFor(Plain));

    [TestMethod]
    public void ComparedFor_SecureTargetAndOtherOriginTlsOptions_AreNotEqual() =>
        Assert.AreNotEqual(SettingsOf(Insecure()).ComparedFor(Secure), SettingsOf(new EasyTlsOptions()).ComparedFor(Secure));

    [TestMethod]
    public void ComparedFor_PlainTargetAndOtherProxyTlsOptions_AreEqual() =>
        Assert.AreEqual(SettingsOf(InsecureProxy()).ComparedFor(Plain), SettingsOf(new EasyTlsOptions()).ComparedFor(Plain));

    [TestMethod]
    public void ComparedFor_PlainTargetThroughHttpsProxyAndOtherProxyTlsOptions_AreNotEqual()
    {
        var tunnelled = Plain with { Proxy = new ProxyEndpoint(ProxyKind.Https, "proxy.example", 8443, null) };

        Assert.AreNotEqual(SettingsOf(InsecureProxy()).ComparedFor(tunnelled), SettingsOf(new EasyTlsOptions()).ComparedFor(tunnelled));
    }

    [TestMethod]
    public void ComparedFor_PlainTargetThroughHttpProxyAndOtherProxyTlsOptions_AreEqual()
    {
        var tunnelled = Plain with { Proxy = new ProxyEndpoint(ProxyKind.Http, "proxy.example", 8080, null) };

        Assert.AreEqual(SettingsOf(InsecureProxy()).ComparedFor(tunnelled), SettingsOf(new EasyTlsOptions()).ComparedFor(tunnelled));
    }

    [TestMethod]
    public void ComparedFor_GroupsDifferingOnlyInSslRequired_AreEqual() =>
        Assert.AreEqual(SettingsOf(new EasyTlsOptions(), UseSsl.All).ComparedFor(Plain), SettingsOf(new EasyTlsOptions()).ComparedFor(Plain));

    [TestMethod]
    [DataRow(UseSsl.All, true)]
    [DataRow(UseSsl.Control, true)]
    [DataRow(UseSsl.Try, false)]
    [DataRow(UseSsl.None, false)]
    public void RequiresNewConnectionFor_PlainHttpTarget_FollowsTheRequiredLevel(UseSsl useSsl, bool expected) =>
        Assert.AreEqual(expected, SettingsOf(new EasyTlsOptions(), useSsl).RequiresNewConnectionFor(Plain));

    [TestMethod]
    public void RequiresNewConnectionFor_SecureTargetOfAGroupRequiringTls_IsFalse() =>
        Assert.IsFalse(SettingsOf(new EasyTlsOptions(), UseSsl.All).RequiresNewConnectionFor(Secure));

    private static EasyTlsOptions Insecure() => new() { Origin = new TlsPeerOptions { VerifyPeer = false } };

    private static EasyTlsOptions InsecureProxy() => new() { Proxy = new TlsPeerOptions { VerifyPeer = false } };

    private static OptionGroupConnectionSettings SettingsOf(EasyTlsOptions tls, UseSsl useSsl = UseSsl.None) =>
        OptionGroupConnectionSettings.Of(new EngineToolOptions(false, false, null, null), new EasyNetworkOptions { UseSsl = useSsl }, tls, new EasyHttpOptions(), new EasyProxyOptions());
}
