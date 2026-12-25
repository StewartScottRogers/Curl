namespace Curl.Extension.Abstractions;

[TestClass]
public sealed class ExtensionTlsTrustTests
{
    [TestMethod]
    public void Default_VerifiesCertificatesAndChecksRevocation()
    {
        var trust = new ExtensionTlsTrust();

        Assert.IsFalse(trust.Insecure);
        Assert.IsFalse(trust.SkipRevocationCheck);
        Assert.IsFalse(trust.ProxyInsecure);
        Assert.IsNull(trust.CaCertificateFile);
        Assert.IsNull(trust.CaCertificateDirectory);
        Assert.IsNull(trust.PinnedPublicKey);
        Assert.IsNull(trust.ProxyCaCertificateFile);
        Assert.IsNull(trust.ProxyCaCertificateDirectory);
        Assert.IsNull(trust.ProxyPinnedPublicKey);
    }

    [TestMethod]
    public void NoTrustGiven_OptionValuesUseTheVerifyingDefault()
    {
        Assert.IsFalse(ExtensionOptionValues.None.TlsTrust.SkipRevocationCheck);
        Assert.IsFalse(ExtensionOptionValues.None.TlsTrust.Insecure);
    }

    [TestMethod]
    public void SkipRevocationCheck_WhenGiven_IsKept() =>
        Assert.IsTrue(new ExtensionTlsTrust(SkipRevocationCheck: true).SkipRevocationCheck);
}
