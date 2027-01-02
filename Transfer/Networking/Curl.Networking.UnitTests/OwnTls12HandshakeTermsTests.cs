using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;
using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// Pins what the TLS options leave a handler that runs its own TLS 1.2 or DTLS 1.2 handshake, in both curl builds (ADR-2054,
/// EXT-348 and EXT-349).
/// </summary>
[TestClass]
public sealed class OwnTls12HandshakeTermsTests
{
    private const bool Schannel = true;

    private const bool OpenSsl = false;

    private const ushort EcdsaGcm = 0xC02B;

    private const ushort RsaGcm = 0xC02F;

    private const ushort EcdsaCcm8 = 0xC0AE;

    private static readonly ushort[] Runnable = [EcdsaGcm, RsaGcm, EcdsaCcm8];

    [TestMethod]
    [DataRow(Schannel)]
    [DataRow(OpenSsl)]
    public void Terms_WithoutOptions_LeaveEverySuiteAndGiveNoCertificate(bool matchesSchannelBuild)
    {
        using OwnHandshakeTerms terms = Terms(new TlsClientOptions(), matchesSchannelBuild);

        Assert.IsFalse(terms.IsRefused, terms.ErrorMessage);
        CollectionAssert.AreEqual(Runnable, terms.CipherSuites.ToArray());
        Assert.IsNull(terms.ClientCertificateFor([]));
    }

    [TestMethod]
    [DataRow(Schannel)]
    [DataRow(OpenSsl)]
    public void Terms_CertStatus_HoldAJudgeOfTheStapledResponseInBothBuilds(bool matchesSchannelBuild)
    {
        using OwnHandshakeTerms asked = Terms(new TlsClientOptions { RequiresCertificateStatusOfOwnHandshake = true }, matchesSchannelBuild);
        using OwnHandshakeTerms without = Terms(new TlsClientOptions(), matchesSchannelBuild);

        Assert.IsNotNull(asked.RefusalOfStapledStatus);
        Assert.IsNull(without.RefusalOfStapledStatus);
    }

    [TestMethod]
    [DataRow(Schannel, TlsVersion.SystemDefault, TlsVersion.Tls11, false)]
    [DataRow(OpenSsl, TlsVersion.SystemDefault, TlsVersion.Tls11, false)]
    [DataRow(Schannel, TlsVersion.SystemDefault, TlsVersion.Tls10, false)]
    [DataRow(Schannel, TlsVersion.Tls13, TlsVersion.SystemDefault, false)]
    [DataRow(OpenSsl, TlsVersion.Tls13, TlsVersion.SystemDefault, false)]
    [DataRow(Schannel, TlsVersion.Tls12, TlsVersion.SystemDefault, true)]
    [DataRow(OpenSsl, TlsVersion.Tls12, TlsVersion.SystemDefault, true)]
    [DataRow(OpenSsl, TlsVersion.Tls10, TlsVersion.Tls12, true)]
    public void Terms_AVersionRange_RefuseWithExit35OnlyOneThatLeavesOutTls12(bool matchesSchannelBuild, TlsVersion minimum, TlsVersion maximum, bool isAllowed)
    {
        using OwnHandshakeTerms terms = Terms(new TlsClientOptions(MinimumVersion: minimum, MaximumVersion: maximum), matchesSchannelBuild);

        Assert.AreEqual(isAllowed ? CurlExitCode.Ok : CurlExitCode.SslConnectError, terms.ExitCode);
        Assert.AreEqual(isAllowed ? null : OwnTls12HandshakeTerms.VersionRuledOut, terms.ErrorMessage);
    }

    [TestMethod]
    [DataRow(Schannel, "NOPE", CurlExitCode.SslCipher)]
    [DataRow(OpenSsl, "NOPE", CurlExitCode.SslCipher)]
    [DataRow(Schannel, "CALG_RSA_KEYX", CurlExitCode.SslConnectError)]
    [DataRow(OpenSsl, "AES256-SHA", CurlExitCode.SslConnectError)]
    [DataRow(OpenSsl, "ECDHE-ECDSA-AES128-GCM-SHA256:@SECLEVEL=4", CurlExitCode.SslConnectError)]
    public void Terms_CiphersThatNameNoneOfTheHandlers_RefuseTheHandshake(bool matchesSchannelBuild, string ciphers, CurlExitCode expected)
    {
        using OwnHandshakeTerms terms = Terms(new TlsClientOptions(Ciphers: ciphers), matchesSchannelBuild);

        Assert.AreEqual(expected, terms.ExitCode);
        Assert.IsFalse(string.IsNullOrEmpty(terms.ErrorMessage));
    }

    [TestMethod]
    [DataRow(Schannel, "CALG_ECDSA:CALG_AES_128", new[] { EcdsaGcm })]
    [DataRow(Schannel, "USE_STRONG_CRYPTO", new[] { EcdsaGcm, RsaGcm, EcdsaCcm8 })]
    [DataRow(OpenSsl, "ECDHE-RSA-AES128-GCM-SHA256", new[] { RsaGcm })]
    [DataRow(OpenSsl, "ECDHE-ECDSA-AES128-CCM8:ECDHE-ECDSA-AES128-GCM-SHA256", new[] { EcdsaGcm, EcdsaCcm8 })]
    [DataRow(OpenSsl, "ECDHE-ECDSA-AES128-CCM8:ECDHE-ECDSA-AES128-GCM-SHA256:@SECLEVEL=3", new[] { EcdsaGcm })]
    public void Terms_CiphersThatNameSomeOfTheHandlers_LeaveThoseInItsOrder(bool matchesSchannelBuild, string ciphers, ushort[] expected)
    {
        using OwnHandshakeTerms terms = Terms(new TlsClientOptions(Ciphers: ciphers), matchesSchannelBuild);

        Assert.IsFalse(terms.IsRefused, terms.ErrorMessage);
        CollectionAssert.AreEqual(expected, terms.CipherSuites.ToArray());
    }

    [TestMethod]
    public void Terms_Tls13CiphersAlone_LeaveTheTls12Suites()
    {
        using OwnHandshakeTerms terms = Terms(new TlsClientOptions(Tls13Ciphers: "TLS_AES_128_GCM_SHA256"), OpenSsl);

        CollectionAssert.AreEqual(Runnable, terms.CipherSuites.ToArray());
    }

    [TestMethod]
    public void SelectCipherSuites_TheSystemLeavesNothingToOffer_IsItsRefusal()
    {
        ConnectResult refusal = ConnectResult.Failed(CurlExitCode.SslConnectError, "nothing left");

        Assert.AreSame(refusal, OwnTls12HandshakeTerms.SelectCipherSuites(new TlsClientOptions(), Schannel, refusal, Runnable).Failure);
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
    public void Terms_ACertificateWithItsKey_GiveItToSignWith()
    {
        using X509Certificate2 certificate = ClientCertificate();
        byte[] pem = System.Text.Encoding.ASCII.GetBytes(certificate.ExportCertificatePem() + "\n" + certificate.GetECDsaPrivateKey()!.ExportPkcs8PrivateKeyPem());

        using OwnHandshakeTerms terms = Terms(new TlsClientOptions { ClientCertificateBlob = pem }, OpenSsl);

        Assert.IsFalse(terms.IsRefused, terms.ErrorMessage);
        IOwnHandshakeClientCertificate given = terms.ClientCertificateFor([])!;
        CollectionAssert.AreEqual(certificate.RawData, given.CertificateChain[0]);
        Assert.IsTrue(given.CanSign(TlsSignatureScheme.EcdsaSecp256r1Sha256));
        Assert.IsFalse(given.CanSign(TlsSignatureScheme.RsaPkcs1Sha256));
        byte[] messages = [1, 2, 3];
        byte[] signature = given.Sign(TlsSignatureScheme.EcdsaSecp256r1Sha256, messages);
        Assert.IsTrue(certificate.GetECDsaPublicKey()!.VerifyData(messages, signature, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence));
    }

    [TestMethod]
    public void With_ACertificateThatCannotBePresented_IsExit58AndDisposesIt()
    {
        DisposalRecorder owned = new();

        using OwnHandshakeTerms terms = OwnTls12HandshakeTerms.With(Runnable, owned, null, null);

        Assert.AreEqual(CurlExitCode.SslCertProblem, terms.ExitCode);
        Assert.AreEqual(OwnTls12HandshakeTerms.ClientCertificateUnusable, terms.ErrorMessage);
        Assert.IsTrue(owned.IsDisposed);
    }

    [TestMethod]
    public void With_AChooser_AsksItWithTheAuthoritiesOfTheRequest()
    {
        DisposalRecorder owned = new();
        IReadOnlyList<byte[]>? asked = null;
        byte[][] authorities = [[0x30, 0x00]];

        OwnHandshakeTerms terms = OwnTls12HandshakeTerms.With(Runnable, owned, null, names =>
        {
            asked = names;
            return null;
        });

        Assert.IsNull(terms.ClientCertificateFor(authorities));
        Assert.AreSame(authorities, asked);
        Assert.IsFalse(owned.IsDisposed);
        terms.Dispose();
        Assert.IsTrue(owned.IsDisposed);
    }

    [TestMethod]
    public void CanSign_AChainOpenSslRefusesToSend_IsFalse()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        TlsClientCertificate certificate = new([[1]], new EcdsaTlsSigningKey(key));

        Assert.IsTrue(OwnTls12HandshakeClientCertificate.Of(certificate)!.CanSign(TlsSignatureScheme.EcdsaSecp256r1Sha256));
        Assert.IsFalse(OwnTls12HandshakeClientCertificate.Of(certificate with { IsChainRefused = true })!.CanSign(TlsSignatureScheme.EcdsaSecp256r1Sha256));
    }

    [TestMethod]
    public void EveryOtherProvider_GivesTheTermsOfTheOneItStandsFor()
    {
        TlsClientOptions tls13Only = new(MinimumVersion: TlsVersion.Tls13);
        ITlsProvider refusing = new SslStreamTlsProvider(tls13Only, Schannel, TimeProvider.System, new FakeClientCertificateStore());
        ITlsProvider allowing = Provider(new TlsClientOptions(), Schannel);
        var target = new ConnectTarget("proxy.example", 443, UseTls: true) { IsForwardProxy = true };

        using OwnHandshakeTerms sslStream = refusing.TermsOfOwnTls12Handshake(Runnable);
        using OwnHandshakeTerms origin = new ForwardProxyAwareTlsProvider(refusing, allowing).TermsOfOwnTls12Handshake(Runnable);
        using OwnHandshakeTerms proxy = new ForwardProxyAwareTlsProvider(allowing, refusing).TrustedFor(target).TermsOfOwnTls12Handshake(Runnable);

        Assert.IsTrue(sslStream.IsRefused);
        Assert.IsTrue(origin.IsRefused);
        Assert.IsTrue(proxy.IsRefused);
        Assert.ThrowsExactly<ArgumentNullException>(() => allowing.TermsOfOwnTls12Handshake(null!));
    }

    // ADR-2065 (BL-7723): the OpenSSL build reads --curves and --sigalgs as for https; the Schannel build ignores both.
    [TestMethod]
    public void Terms_CurvesAndSigalgsInTheOpenSslBuild_LeaveOnlyWhatTheyName()
    {
        using OwnHandshakeTerms terms = Terms(new TlsClientOptions(Curves: "X25519", SignatureAlgorithms: "ECDSA+SHA384"), OpenSsl);

        CollectionAssert.AreEqual(new ushort[] { 0x001D }, terms.Groups!.Supported.ToArray());
        CollectionAssert.AreEqual(new ushort[] { 0x0503 }, terms.SignatureSchemes!.ToArray());
    }

    [TestMethod]
    public void Terms_CurvesAndSigalgsInTheSchannelBuild_AreIgnored()
    {
        using OwnHandshakeTerms terms = Terms(new TlsClientOptions(Curves: "X25519", SignatureAlgorithms: "ECDSA+SHA384"), Schannel);

        CollectionAssert.Contains(terms.Groups!.Supported.ToArray(), (ushort)0x0017);
        CollectionAssert.Contains(terms.SignatureSchemes!.ToArray(), (ushort)0x0403);
    }

    [TestMethod]
    [DataRow("nosuchcurve", null, CurlExitCode.SslCipher)]
    [DataRow(null, "nosuchscheme", CurlExitCode.SslCipher)]
    public void Terms_ARefusedCurvesOrSigalgsList_RefusesAsForHttps(string? curves, string? signatureAlgorithms, CurlExitCode expected)
    {
        using OwnHandshakeTerms terms = Terms(new TlsClientOptions(Curves: curves, SignatureAlgorithms: signatureAlgorithms), OpenSsl);

        Assert.AreEqual(expected, terms.ExitCode);
    }

    // BL-7738: --engine is loaded before anything else is read, as for https and QUIC.
    [TestMethod]
    [DataRow("bogus", CurlExitCode.SslEngineNotFound, OpenSslEngineLoad.EngineNotFoundMessage)]
    [DataRow("dynamic", CurlExitCode.SslEngineInitFailed, OpenSslEngineLoad.DynamicEngineFailedMessage)]
    public void Terms_AnEngineInTheOpenSslBuild_RefusesBeforeTheListsAreRead(string engine, CurlExitCode exitCode, string message)
    {
        using OwnHandshakeTerms terms = Terms(new TlsClientOptions(Ciphers: "NOPE") { Engine = engine }, OpenSsl);

        Assert.AreEqual((exitCode, message), (terms.ExitCode, terms.ErrorMessage));
    }

    [TestMethod]
    public void Terms_AnEngineInTheSchannelBuild_IsIgnored()
    {
        using OwnHandshakeTerms terms = Terms(new TlsClientOptions { Engine = "bogus" }, Schannel);

        Assert.IsFalse(terms.IsRefused, terms.ErrorMessage);
    }

    [TestMethod]
    public void Terms_ASuiteWindowsTurnsOff_IsNotOffered()
    {
        using OwnHandshakeTerms withoutAes128Gcm = TermsUnder(new WindowsTlsPolicy { CipherSuites = ["TLS_ECDHE_RSA_WITH_AES_128_GCM_SHA256"] }, Schannel);
        using OwnHandshakeTerms openSsl = TermsUnder(new WindowsTlsPolicy { CipherSuites = [] }, OpenSsl);

        CollectionAssert.AreEqual(new[] { RsaGcm }, withoutAes128Gcm.CipherSuites.ToArray(), "CCM_8 goes with the ECDSA AES 128 GCM suite");
        CollectionAssert.AreEqual(Runnable, openSsl.CipherSuites.ToArray());
    }

    [TestMethod]
    public void Terms_WindowsTurningEverySuiteOff_RefusesWithExit35()
    {
        using OwnHandshakeTerms terms = TermsUnder(new WindowsTlsPolicy { CipherSuites = ["TLS_ECDHE_RSA_WITH_AES_256_GCM_SHA384"] }, Schannel);

        Assert.AreEqual((CurlExitCode.SslConnectError, TlsFailureMessages.SchannelNothingToOffer), (terms.ExitCode, terms.ErrorMessage));
    }

    private static OwnHandshakeTerms TermsUnder(WindowsTlsPolicy policy, bool matchesSchannelBuild) =>
        new HandBuiltTlsProvider(new TlsClientOptions(), matchesSchannelBuild, TimeProvider.System, new FakeClientCertificateStore(), SystemTlsRandomSource.Instance, windowsPolicy: policy)
            .TermsOfOwnTls12Handshake(Runnable);

    private static OwnHandshakeTerms Terms(TlsClientOptions options, bool matchesSchannelBuild) =>
        Provider(options, matchesSchannelBuild).TermsOfOwnTls12Handshake(Runnable);

    private static HandBuiltTlsProvider Provider(TlsClientOptions options, bool matchesSchannelBuild) =>
        new(options, matchesSchannelBuild, TimeProvider.System, new FakeClientCertificateStore(), SystemTlsRandomSource.Instance);

    private static X509Certificate2 ClientCertificate()
    {
        ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return new CertificateRequest("CN=client", key, HashAlgorithmName.SHA256).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }

    private sealed class DisposalRecorder : IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }
}
