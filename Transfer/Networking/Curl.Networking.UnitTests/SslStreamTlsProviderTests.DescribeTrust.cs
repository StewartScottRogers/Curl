namespace Curl.Networking;

/// <summary>
/// Pins what <see cref="SslStreamTlsProvider.DescribeTrust" /> tells the Schannel build's
/// <c>schannel:</c> lines (BL-1083): <c>--ssl-auto-client-cert</c> and whether the target is
/// an IP address.
/// </summary>
public sealed partial class SslStreamTlsProviderTests
{
    [TestMethod]
    [DataRow("127.0.0.1", true)]
    [DataRow("[::1]", true)]
    [DataRow("::1", true)]
    [DataRow("localhost", false)]
    [DataRow("example.com", false)]
    public void DescribeTrust_TargetHost_SaysWhetherItIsAnIpAddress(string targetHost, bool expected)
    {
        Diagnostics.Arrange("target host", targetHost);

        var trust = SslStreamTlsProvider.DescribeTrust(new TlsClientOptions(), targetHost);

        Diagnostics.Act("targets IP address", trust.TargetsIpAddress);
        Diagnostics.Assert("targets IP address", expected, trust.TargetsIpAddress);
        Assert.AreEqual(expected, trust.TargetsIpAddress);
    }

    [TestMethod]
    [DataRow("CALG_AES_128", true)]
    [DataRow(null, false)]
    public void DescribeTrust_Ciphers_SaysWhetherAListIsSet(string? ciphers, bool expected)
    {
        Diagnostics.Arrange("ciphers", ciphers);

        var trust = SslStreamTlsProvider.DescribeTrust(new TlsClientOptions(Ciphers: ciphers), "localhost");

        Diagnostics.Act("has cipher list", trust.HasCipherList);
        Diagnostics.Assert("has cipher list", expected, trust.HasCipherList);
        Assert.AreEqual(expected, trust.HasCipherList);
    }

    // STD-495: curl's Schannel build warns of a cipher list only when it would offer TLS 1.3 beside an earlier version.
    [TestMethod]
    [DataRow(TlsVersion.SystemDefault, TlsVersion.Tls13, true)]
    [DataRow(TlsVersion.Tls12, TlsVersion.SystemDefault, true)]
    [DataRow(TlsVersion.SystemDefault, TlsVersion.Tls12, false)]
    [DataRow(TlsVersion.Tls13, TlsVersion.SystemDefault, false)]
    public void DescribeTrust_CiphersWithAVersionRange_SaysWhetherTls13WouldBeOfferedBesideAnEarlierVersion(TlsVersion minimum, TlsVersion maximum, bool expected)
    {
        var options = new TlsClientOptions(Ciphers: "AES128-SHA", MinimumVersion: minimum, MaximumVersion: maximum);

        Assert.AreEqual(expected, SslStreamTlsProvider.DescribeTrust(options, "localhost").HasCipherList);
    }

    // curl's ossl_init_ssl applies --ciphers below a TLS 1.3 minimum and --tls13-ciphers up to a TLS 1.3 maximum (STD-372).
    [TestMethod]
    [DataRow(TlsVersion.SystemDefault, TlsVersion.SystemDefault, "A", "B", "A", "B")]
    [DataRow(TlsVersion.Tls12, TlsVersion.Tls12, "A", "B", "A", null)]
    [DataRow(TlsVersion.Tls13, TlsVersion.SystemDefault, "A", "B", null, "B")]
    [DataRow(TlsVersion.Tls12, TlsVersion.Tls13, null, null, null, null)]
    public void DescribeTrust_CipherLists_AreAppliedAsCurlAppliesThem(TlsVersion minimum, TlsVersion maximum, string? ciphers, string? tls13Ciphers, string? expectedCipherSelection, string? expectedTls13Selection)
    {
        Diagnostics.Arrange("range", $"{minimum}..{maximum}");

        var trust = SslStreamTlsProvider.DescribeTrust(new TlsClientOptions(MinimumVersion: minimum, MaximumVersion: maximum, Ciphers: ciphers, Tls13Ciphers: tls13Ciphers), "localhost");

        Diagnostics.Act("cipher selection", trust.CipherSelection);
        Diagnostics.Act("TLS 1.3 cipher selection", trust.Tls13CipherSelection);
        Assert.AreEqual(expectedCipherSelection, trust.CipherSelection);
        Assert.AreEqual(expectedTls13Selection, trust.Tls13CipherSelection);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void DescribeTrust_CaCertificateBlob_SaysWhetherOneIsSet(bool hasBlob)
    {
        Diagnostics.Arrange("CA blob", hasBlob);
        var options = hasBlob ? new TlsClientOptions(CaCertificateBlob: new byte[] { 0x2D }) : new TlsClientOptions();

        var trust = SslStreamTlsProvider.DescribeTrust(options, "localhost");

        Diagnostics.Act("has CA blob", trust.HasCaCertificateBlob);
        Diagnostics.Assert("has CA blob", hasBlob, trust.HasCaCertificateBlob);
        Assert.AreEqual(hasBlob, trust.HasCaCertificateBlob);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void DescribeTrust_AutoClientCertificate_IsCarried(bool autoClientCertificate)
    {
        Diagnostics.Arrange("auto client cert", autoClientCertificate);

        var trust = SslStreamTlsProvider.DescribeTrust(new TlsClientOptions(AutoClientCertificate: autoClientCertificate), "localhost");

        Diagnostics.Act("uses automatic client certificate", trust.UsesAutomaticClientCertificate);
        Diagnostics.Assert("uses automatic client certificate", autoClientCertificate, trust.UsesAutomaticClientCertificate);
        Assert.AreEqual(autoClientCertificate, trust.UsesAutomaticClientCertificate);
    }
}
