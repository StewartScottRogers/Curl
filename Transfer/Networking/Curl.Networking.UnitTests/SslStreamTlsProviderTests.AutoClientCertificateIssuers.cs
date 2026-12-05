using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Networking;

/// <summary>
/// BL-6423: on Windows, <c>--ssl-auto-client-cert</c> against a server that requires a client
/// certificate from an authority no certificate of the store chains to presents none, so the
/// server ends the handshake and the transfer is exit 56 <c>SEC_E_ILLEGAL_MESSAGE</c>, as curl
/// 8.23.0 reports it (measured against <c>openssl s_server -Verify 1</c> with a throwaway CA and
/// <c>--cacert</c>); a certificate named with <c>--cert</c> is offered whatever authorities the
/// server names.
/// </summary>
public sealed partial class SslStreamTlsProviderTests
{
    private static readonly string[] s_unrelatedAuthority = ["CN=Some Other Authority"];

    [TestMethod]
    public void ToCertificateSelection_ForAnAutomaticCertificateInTheSchannelBuild_OffersItWhenTheServerNamesItsIssuer()
    {
        var callback = SslStreamTlsProvider.ToCertificateSelection([s_clientCertificate], matchesSchannelBuild: true, chosenAutomatically: true)!;

        var offered = callback(this, CertificateHost, [], null, [s_clientCertificate.Issuer]);

        Diagnostics.Assert("offered", s_clientCertificate.Thumbprint, (offered as X509Certificate2)?.Thumbprint);
        Assert.AreSame(s_clientCertificate, offered);
    }

    [TestMethod]
    public void ToCertificateSelection_ForAnAutomaticCertificateInTheSchannelBuild_OffersNoneWhenTheServerNamesOnlyOtherAuthorities()
    {
        var callback = SslStreamTlsProvider.ToCertificateSelection([s_clientCertificate], matchesSchannelBuild: true, chosenAutomatically: true)!;

        var offered = callback(this, CertificateHost, [], null, s_unrelatedAuthority);

        Diagnostics.Assert("offered", null, offered);
        Assert.IsNull(offered);
    }

    [TestMethod]
    public void ToCertificateSelection_ForACertCertificateInTheSchannelBuild_OffersItWhateverAuthoritiesTheServerNames()
    {
        var callback = SslStreamTlsProvider.ToCertificateSelection([s_clientCertificate], matchesSchannelBuild: true, chosenAutomatically: false)!;

        var offered = callback(this, CertificateHost, [], null, s_unrelatedAuthority);

        Assert.AreSame(s_clientCertificate, offered);
    }

    [TestMethod]
    public void ToCertificateSelection_ForAnAutomaticCertificateInTheOpenSslBuild_OffersItWhateverAuthoritiesTheServerNames()
    {
        var callback = SslStreamTlsProvider.ToCertificateSelection([s_clientCertificate], matchesSchannelBuild: false, chosenAutomatically: true)!;

        var offered = callback(this, CertificateHost, [], null, s_unrelatedAuthority);

        Assert.AreSame(s_clientCertificate, offered);
    }

    [TestMethod]
    public void ToCertificateSelection_WithoutACertificate_IsNoCallbackInTheSchannelBuildAndAnEmptyOneInTheOpenSslBuild()
    {
        var schannel = SslStreamTlsProvider.ToCertificateSelection([], matchesSchannelBuild: true, chosenAutomatically: false);
        var openSsl = SslStreamTlsProvider.ToCertificateSelection([], matchesSchannelBuild: false, chosenAutomatically: false)!;

        Assert.IsNull(schannel);
        Assert.IsNull(openSsl(this, CertificateHost, [], null, []));
    }

    [TestMethod]
    public void ToCertificateSelection_ForAnAutomaticCertificateInTheSchannelBuild_OffersALaterStoreCertificateThatChainsToTheNamedAuthority()
    {
        using var first = IssuedBy("CN=Authority The Server Does Not Name");
        using var second = IssuedBy("CN=Authority The Server Names");
        var callback = SslStreamTlsProvider.ToCertificateSelection([first, second], matchesSchannelBuild: true, chosenAutomatically: true)!;

        var offered = callback(this, CertificateHost, [], null, [second.Issuer]);

        Diagnostics.Assert("offered", second.Thumbprint, (offered as X509Certificate2)?.Thumbprint);
        Assert.AreSame(second, offered);
    }

    [TestMethod]
    public void KeepOfferedOrFirst_KeepsTheOfferedCertificateAndDisposesTheOthers()
    {
        using var first = IssuedBy("CN=First Authority");
        using var second = IssuedBy("CN=Second Authority");

        var kept = SslStreamTlsProvider.KeepOfferedOrFirst([first, second], second);

        Assert.AreSame(second, kept);
        Assert.AreNotEqual(IntPtr.Zero, second.Handle);
        Assert.AreEqual(IntPtr.Zero, first.Handle);
    }

    [TestMethod]
    public void KeepOfferedOrFirst_WhenNoneWasOffered_KeepsTheFirstAndDisposesTheOthers()
    {
        using var first = IssuedBy("CN=First Authority");
        using var second = IssuedBy("CN=Second Authority");

        var kept = SslStreamTlsProvider.KeepOfferedOrFirst([first, second], null);

        Assert.AreSame(first, kept);
        Assert.AreEqual(IntPtr.Zero, second.Handle);
    }

    [TestMethod]
    public void KeepOfferedOrFirst_WithNoCertificates_KeepsNone()
    {
        Assert.IsNull(SslStreamTlsProvider.KeepOfferedOrFirst([], null));
    }

    // A leaf certificate with its private key, issued by a throwaway authority of the given name.
    private static X509Certificate2 IssuedBy(string authorityName)
    {
        using var authorityKey = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
        var authorityRequest = new CertificateRequest(authorityName, authorityKey, System.Security.Cryptography.HashAlgorithmName.SHA256);
        authorityRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using var authority = authorityRequest.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(2));
        using var leafKey = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
        var leafRequest = new CertificateRequest("CN=Curl Auto Client", leafKey, System.Security.Cryptography.HashAlgorithmName.SHA256);
        using var issued = leafRequest.Create(authority, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1), Guid.NewGuid().ToByteArray());
        return issued.CopyWithPrivateKey(leafKey);
    }
}
