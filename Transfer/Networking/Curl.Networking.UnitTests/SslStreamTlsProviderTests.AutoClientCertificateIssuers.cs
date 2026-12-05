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
        var callback = SslStreamTlsProvider.ToCertificateSelection(s_clientCertificate, matchesSchannelBuild: true, chosenAutomatically: true)!;

        var offered = callback(this, CertificateHost, [], null, [s_clientCertificate.Issuer]);

        Diagnostics.Assert("offered", s_clientCertificate.Thumbprint, (offered as X509Certificate2)?.Thumbprint);
        Assert.AreSame(s_clientCertificate, offered);
    }

    [TestMethod]
    public void ToCertificateSelection_ForAnAutomaticCertificateInTheSchannelBuild_OffersNoneWhenTheServerNamesOnlyOtherAuthorities()
    {
        var callback = SslStreamTlsProvider.ToCertificateSelection(s_clientCertificate, matchesSchannelBuild: true, chosenAutomatically: true)!;

        var offered = callback(this, CertificateHost, [], null, s_unrelatedAuthority);

        Diagnostics.Assert("offered", null, offered);
        Assert.IsNull(offered);
    }

    [TestMethod]
    public void ToCertificateSelection_ForACertCertificateInTheSchannelBuild_OffersItWhateverAuthoritiesTheServerNames()
    {
        var callback = SslStreamTlsProvider.ToCertificateSelection(s_clientCertificate, matchesSchannelBuild: true, chosenAutomatically: false)!;

        var offered = callback(this, CertificateHost, [], null, s_unrelatedAuthority);

        Assert.AreSame(s_clientCertificate, offered);
    }

    [TestMethod]
    public void ToCertificateSelection_ForAnAutomaticCertificateInTheOpenSslBuild_OffersItWhateverAuthoritiesTheServerNames()
    {
        var callback = SslStreamTlsProvider.ToCertificateSelection(s_clientCertificate, matchesSchannelBuild: false, chosenAutomatically: true)!;

        var offered = callback(this, CertificateHost, [], null, s_unrelatedAuthority);

        Assert.AreSame(s_clientCertificate, offered);
    }

    [TestMethod]
    public void ToCertificateSelection_WithoutACertificate_IsNoCallbackInTheSchannelBuildAndAnEmptyOneInTheOpenSslBuild()
    {
        var schannel = SslStreamTlsProvider.ToCertificateSelection(null, matchesSchannelBuild: true, chosenAutomatically: false);
        var openSsl = SslStreamTlsProvider.ToCertificateSelection(null, matchesSchannelBuild: false, chosenAutomatically: false)!;

        Assert.IsNull(schannel);
        Assert.IsNull(openSsl(this, CertificateHost, [], null, []));
    }
}
