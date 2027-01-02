using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Tls;

using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>Pins what the TLS options leave a handler that runs its own QUIC handshake, in both curl builds (BL-7721, EXT-352, EXT-353, ADR-2057).</summary>
[TestClass]
public sealed class QuicTlsOptionsTests
{
    private const bool Schannel = true;

    private const bool OpenSsl = false;

    private static readonly ushort[] DefaultSuites = [0x1302, 0x1303, 0x1301];

    [TestMethod]
    [DataRow(Schannel)]
    [DataRow(OpenSsl)]
    public void Terms_WithoutOptions_AreTheDefaultSuitesAndNoCertificate(bool matchesSchannelBuild)
    {
        using OwnHandshakeTerms terms = Terms(new TlsClientOptions(), matchesSchannelBuild);

        Assert.IsFalse(terms.IsRefused, terms.ErrorMessage);
        CollectionAssert.AreEqual(DefaultSuites, terms.CipherSuites.ToArray());
        Assert.IsNull(terms.ClientCertificateFor([]));
    }

    [TestMethod]
    [DataRow(Schannel, TlsVersion.Tls10, true)]
    [DataRow(OpenSsl, TlsVersion.Tls11, true)]
    [DataRow(Schannel, TlsVersion.Tls12, true)]
    [DataRow(OpenSsl, TlsVersion.Tls12, true)]
    [DataRow(Schannel, TlsVersion.Tls13, false)]
    [DataRow(OpenSsl, TlsVersion.Tls13, false)]
    public void Terms_AVersionCeiling_RuleOutAHandshakeBelowTls13(bool matchesSchannelBuild, TlsVersion maximum, bool isRefused)
    {
        using OwnHandshakeTerms terms = Terms(new TlsClientOptions(MaximumVersion: maximum), matchesSchannelBuild);

        Assert.AreEqual(isRefused ? CurlExitCode.SslConnectError : CurlExitCode.Ok, terms.ExitCode);
        Assert.AreEqual(isRefused ? QuicTlsOptions.VersionRuledOut : null, terms.ErrorMessage);
    }

    [TestMethod]
    [DataRow(Schannel)]
    [DataRow(OpenSsl)]
    public void Terms_Tls13Ciphers_AreTheSuitesItNamesThatQuicProtects(bool matchesSchannelBuild)
    {
        using OwnHandshakeTerms terms = Terms(new TlsClientOptions(Tls13Ciphers: "TLS_AES_128_CCM_SHA256:TLS_AES_128_CCM_8_SHA256:TLS_AES_128_GCM_SHA256"), matchesSchannelBuild);

        CollectionAssert.AreEqual(new ushort[] { 0x1304, 0x1301 }, terms.CipherSuites.ToArray());
    }

    [TestMethod]
    [DataRow(Schannel, null, "NOPE")]
    [DataRow(OpenSsl, null, "NOPE")]
    [DataRow(OpenSsl, null, "TLS_AES_128_CCM_8_SHA256")]
    [DataRow(OpenSsl, "NOPE", null)]
    public void Terms_AListThatLeavesNoSuite_AreExit59(bool matchesSchannelBuild, string? ciphers, string? tls13Ciphers)
    {
        using OwnHandshakeTerms terms = Terms(new TlsClientOptions(Ciphers: ciphers, Tls13Ciphers: tls13Ciphers), matchesSchannelBuild);

        Assert.AreEqual(CurlExitCode.SslCipher, terms.ExitCode);
        StringAssert.Contains(terms.ErrorMessage, ciphers ?? tls13Ciphers);
    }

    [TestMethod]
    [DataRow(Schannel)]
    [DataRow(OpenSsl)]
    public void Terms_Curves_AreTheGroupsItNames(bool matchesSchannelBuild)
    {
        using OwnHandshakeTerms terms = Terms(new TlsClientOptions(Curves: "P-256:X25519"), matchesSchannelBuild);

        Assert.IsFalse(terms.IsRefused, terms.ErrorMessage);
        CollectionAssert.AreEqual(new ushort[] { TlsNamedGroup.Secp256r1, TlsNamedGroup.X25519 }, terms.Groups!.Supported.ToArray());
        CollectionAssert.IsSubsetOf(terms.Groups.KeyShares.ToArray(), terms.Groups.Supported.ToArray());
        Assert.IsNotEmpty(terms.Groups.KeyShares);
    }

    [TestMethod]
    [DataRow(Schannel)]
    [DataRow(OpenSsl)]
    public void Terms_CurvesTheBuildRefuses_AreExit59(bool matchesSchannelBuild)
    {
        using OwnHandshakeTerms terms = Terms(new TlsClientOptions(Curves: "NOPE"), matchesSchannelBuild);

        Assert.AreEqual(CurlExitCode.SslCipher, terms.ExitCode);
        Assert.AreEqual(TlsFailureMessages.CurvesListRefused("NOPE"), terms.ErrorMessage);
    }

    [TestMethod]
    public void Terms_ACurveLibreSslCannotShare_AreExit55AsHttp3Gives()
    {
        using OwnHandshakeTerms terms = Terms(new TlsClientOptions(Curves: "B-571"), Schannel);

        Assert.AreEqual(CurlExitCode.SendError, terms.ExitCode);
        Assert.AreEqual(QuicTlsOptions.HelloUnwritable, terms.ErrorMessage);
    }

    [TestMethod]
    [DataRow(Schannel)]
    [DataRow(OpenSsl)]
    public void Terms_AMissingCertificateFile_AreCurlsExit58(bool matchesSchannelBuild)
    {
        using OwnHandshakeTerms terms = Terms(new TlsClientOptions(ClientCertificate: "nosuch.pem"), matchesSchannelBuild);

        Assert.AreEqual(CurlExitCode.SslCertProblem, terms.ExitCode);
        StringAssert.Contains(terms.ErrorMessage, "nosuch.pem");
    }

    [TestMethod]
    [DataRow(Schannel)]
    [DataRow(OpenSsl)]
    public void Terms_ACertificateWithItsKey_GiveItToSignWith(bool matchesSchannelBuild)
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using X509Certificate2 certificate = new CertificateRequest("CN=client", key, HashAlgorithmName.SHA256).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        byte[] pem = System.Text.Encoding.ASCII.GetBytes(certificate.ExportCertificatePem() + "\n" + key.ExportPkcs8PrivateKeyPem());

        using OwnHandshakeTerms terms = Terms(new TlsClientOptions { ClientCertificateBlob = pem }, matchesSchannelBuild);

        Assert.IsFalse(terms.IsRefused, terms.ErrorMessage);
        IOwnHandshakeClientCertificate given = terms.ClientCertificateFor([])!;
        CollectionAssert.AreEqual(certificate.RawData, given.CertificateChain[0]);
        Assert.IsTrue(given.CanSign(TlsSignatureScheme.EcdsaSecp256r1Sha256));
        Assert.IsFalse(given.CanSign(TlsSignatureScheme.RsaPssRsaeSha256));
        byte[] content = [1, 2, 3];
        Assert.IsTrue(key.VerifyData(content, given.Sign(TlsSignatureScheme.EcdsaSecp256r1Sha256, content), HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence));
    }

    [TestMethod]
    public void With_ACertificateWithoutAKey_IsExit58()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using X509Certificate2 certificate = new CertificateRequest("CN=client", key, HashAlgorithmName.SHA256).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));

        using OwnHandshakeTerms terms = QuicTlsOptions.With(DefaultSuites, null, X509CertificateLoader.LoadCertificate(certificate.RawData), null);

        Assert.AreEqual(CurlExitCode.SslCertProblem, terms.ExitCode);
        Assert.AreEqual(OwnTls12HandshakeTerms.ClientCertificateUnusable, terms.ErrorMessage);
    }

    [TestMethod]
    [DataRow(Schannel)]
    [DataRow(OpenSsl)]
    public void Terms_CertStatus_HoldTheJudgeOfTheStapledResponseInBothBuilds(bool matchesSchannelBuild)
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using X509Certificate2 certificate = new CertificateRequest("CN=client", key, HashAlgorithmName.SHA256).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        byte[] pem = System.Text.Encoding.ASCII.GetBytes(certificate.ExportCertificatePem() + "\n" + key.ExportPkcs8PrivateKeyPem());
        TlsClientOptions asked = new() { RequiresCertificateStatusOfOwnHandshake = true };

        using OwnHandshakeTerms terms = Terms(asked, matchesSchannelBuild);
        using OwnHandshakeTerms withCertificate = Terms(asked with { ClientCertificateBlob = pem }, matchesSchannelBuild);
        using OwnHandshakeTerms without = Terms(new TlsClientOptions(), matchesSchannelBuild);

        Assert.AreEqual("judged", terms.RefusalOfStapledStatus!([], "h", null));
        Assert.AreEqual("judged", withCertificate.RefusalOfStapledStatus!([], "h", null));
        Assert.IsNull(without.RefusalOfStapledStatus);
    }

    [TestMethod]
    [DataRow(false, true, null)]
    [DataRow(false, false, "No OCSP response received")]
    [DataRow(true, true, "OCSP response verification failed")]
    [DataRow(true, false, "No OCSP response received")]
    public void EveryProvider_JudgesTheStapledResponseAsHttp3Does(bool insecure, bool staples, string? refusal)
    {
        using OcspTestPki pki = new();
        byte[]? staple = staples ? pki.Response(DateTimeOffset.UtcNow).Build() : null;
        TlsClientOptions options = new(Insecure: insecure)
        {
            CaCertificateBlob = System.Text.Encoding.ASCII.GetBytes(pki.Ca.ExportCertificatePem()),
            RequiresCertificateStatusOfOwnHandshake = true,
        };
        ITlsProvider[] providers =
        [
            new HandBuiltTlsProvider(options, OpenSsl, TimeProvider.System, new FakeClientCertificateStore(), SystemTlsRandomSource.Instance),
            new SslStreamTlsProvider(options, OpenSsl, TimeProvider.System, new FakeClientCertificateStore()),
        ];

        foreach (ITlsProvider provider in providers)
        {
            using OwnHandshakeTerms terms = provider.TermsOfOwnQuicHandshake();
            using OwnHandshakeTerms dtlsTerms = provider.TermsOfOwnTls12Handshake([0xC02B]);

            // The server sends its leaf alone: the issuer is found in the chain that verified (ADR-1795).
            IReadOnlyList<byte[]> sent = insecure ? pki.Chain : [pki.Leaf.RawData];
            Assert.AreEqual(refusal, terms.RefusalOfStapledStatus!(sent, "localhost", staple), provider.GetType().Name);
            Assert.AreEqual(refusal, dtlsTerms.RefusalOfStapledStatus!(sent, "localhost", staple), provider.GetType().Name);
        }
    }

    [TestMethod]
    public void CanSign_AChainOpenSslRefusesToSend_IsFalse()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        TlsClientCertificate certificate = new([[1]], new EcdsaTlsSigningKey(key)) { IsChainRefused = true };

        Assert.IsFalse(new OwnQuicHandshakeClientCertificate(certificate).CanSign(TlsSignatureScheme.EcdsaSecp256r1Sha256));
    }

    [TestMethod]
    public void EveryProvider_GivesTheTermsOfTheOptionsAsGiven()
    {
        // A list of ciphers takes Schannel off TLS 1.3, and Windows' settings may too; neither reaches curl's QUIC, which runs on LibreSSL.
        var noTls13 = WindowsTlsPolicy.None with { DisabledVersions = [TlsVersion.Tls13] };
        ITlsProvider handBuilt = new HandBuiltTlsProvider(new TlsClientOptions(), Schannel, TimeProvider.System, new FakeClientCertificateStore(), SystemTlsRandomSource.Instance, windowsPolicy: noTls13);
        ITlsProvider refusing = new SslStreamTlsProvider(new TlsClientOptions(MaximumVersion: TlsVersion.Tls12), Schannel, TimeProvider.System, new FakeClientCertificateStore());
        var target = new ConnectTarget("proxy.example", 443, UseTls: true) { IsForwardProxy = true };

        using OwnHandshakeTerms allowed = handBuilt.TermsOfOwnQuicHandshake();
        using OwnHandshakeTerms copied = ((ISystemStoreTrustTlsProvider)handBuilt).WithSystemStoreOnlyTrust().TermsOfOwnQuicHandshake();
        using OwnHandshakeTerms sslStream = refusing.TermsOfOwnQuicHandshake();
        using OwnHandshakeTerms origin = new ForwardProxyAwareTlsProvider(refusing, handBuilt).TermsOfOwnQuicHandshake();
        using OwnHandshakeTerms proxy = new ForwardProxyAwareTlsProvider(handBuilt, refusing).TrustedFor(target).TermsOfOwnQuicHandshake();

        Assert.IsFalse(allowed.IsRefused, allowed.ErrorMessage);
        Assert.IsFalse(copied.IsRefused, copied.ErrorMessage);
        Assert.IsTrue(sslStream.IsRefused);
        Assert.IsTrue(origin.IsRefused);
        Assert.IsTrue(proxy.IsRefused);
    }

    // BL-7724: --engine fails a handler's own QUIC handshake as it fails --http3, and the Schannel build ignores it.
    [TestMethod]
    [DataRow("nosuch", false, CurlExitCode.SslEngineNotFound)]
    [DataRow("dynamic", false, CurlExitCode.SslEngineInitFailed)]
    [DataRow("nosuch", true, CurlExitCode.Ok)]
    public void TermsOfOwnHandshake_AnEngine_FailsAsForHttp3(string engine, bool matchesSchannelBuild, CurlExitCode expected)
    {
        using OwnHandshakeTerms terms = Terms(new TlsClientOptions { Engine = engine }, matchesSchannelBuild);

        Assert.AreEqual(expected, terms.ExitCode);
    }

    private static OwnHandshakeTerms Terms(TlsClientOptions options, bool matchesSchannelBuild) =>
        QuicTlsOptions.TermsOfOwnHandshake(options, matchesSchannelBuild, static (_, _, _) => "judged");
}
