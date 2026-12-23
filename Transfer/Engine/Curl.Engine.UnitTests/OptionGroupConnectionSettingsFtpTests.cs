using Curl.Api.Options.Http;
using Curl.Api.Options.Network;
using Curl.Api.Options.Proxy;
using Curl.Api.Options.Tls;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins that an <c>ftp://</c> control connection, which FTP keeps once <c>AUTH</c> has secured it, is shared only by
/// option groups with the same TLS options, and that one never secured is shared whatever they are, as curl 8.24.0
/// and 8.23.0 were measured to (BL-7098).
/// </summary>
[TestClass]
public sealed class OptionGroupConnectionSettingsFtpTests
{
    private static readonly ConnectTarget Ftp = new("origin.example", 21, false) { PoolScheme = "ftp" };
    private static readonly ConnectTarget Http = new("origin.example", 80, false) { PoolScheme = "http" };

    private static readonly EasyTlsOptions Verifying = new();
    private static readonly EasyTlsOptions Insecure = new() { Origin = new TlsPeerOptions { VerifyPeer = false } };

    [TestMethod]
    [DataRow(UseSsl.Try)]
    [DataRow(UseSsl.Control)]
    [DataRow(UseSsl.All)]
    public void ComparedFor_FtpTargetOfGroupsAskingForTlsWithOtherTlsOptions_AreNotEqual(UseSsl useSsl) =>
        Assert.AreNotEqual(SettingsOf(Insecure, useSsl).ComparedFor(Ftp), SettingsOf(Verifying, useSsl).ComparedFor(Ftp));

    [TestMethod]
    public void ComparedFor_FtpTargetOfGroupsWithTheSameTlsOptions_AreEqual() =>
        Assert.AreEqual(SettingsOf(Insecure, UseSsl.All).ComparedFor(Ftp), SettingsOf(Insecure, UseSsl.All).ComparedFor(Ftp));

    [TestMethod]
    public void ComparedFor_FtpTargetOfGroupsNotAskingForTls_AreEqual() =>
        Assert.AreEqual(SettingsOf(Insecure, UseSsl.None).ComparedFor(Ftp), SettingsOf(Verifying, UseSsl.None).ComparedFor(Ftp));

    [TestMethod]
    public void ComparedFor_HttpTargetOfGroupsAskingForTls_AreEqual() =>
        Assert.AreEqual(SettingsOf(Insecure, UseSsl.Try).ComparedFor(Http), SettingsOf(Verifying, UseSsl.Try).ComparedFor(Http));

    private static OptionGroupConnectionSettings SettingsOf(EasyTlsOptions tls, UseSsl useSsl) =>
        OptionGroupConnectionSettings.Of(new EngineToolOptions(false, false, null, null), new EasyNetworkOptions { UseSsl = useSsl }, tls, new EasyHttpOptions(), new EasyProxyOptions());
}
