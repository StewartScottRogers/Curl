using System.Formats.Asn1;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;
using Curl.Tls;

using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// Pins the OpenSSL build's refusal of a chain that holds a key or a signature below the security level, as
/// curl 8.24.0 on OpenSSL 3.5.10 and 4.1.1 refuses it (STD-519, BL-6975, ADR-1684). A chain is judged as one
/// the platform found no other fault with unless a test says otherwise, so no answer depends on what the
/// platform's own chain engine makes of a weak certificate.
/// </summary>
[TestClass]
public sealed class ServerCertificateVerificationSecurityLevelTests
{
    private const string Host = "level.test";

    private const string ServerKeyRefusal = "SSL certificate problem: EE certificate key too weak";

    private const string IssuerKeyRefusal = "SSL certificate problem: CA certificate key too weak";

    private const string SignatureRefusal = "SSL certificate problem: CA signature digest algorithm too weak";

    private static readonly HashAlgorithmName Sha1 = HashAlgorithmName.SHA1;

    private static readonly HashAlgorithmName Sha256 = HashAlgorithmName.SHA256;

    [TestMethod]
    public void Judge_ServerKeyOf1024Bits_IsExit60WithVerifyResult66()
    {
        using var pki = new Pki(serverKeyBits: 1024);

        AssertRefused(Judge(pki, new TlsClientOptions()), ServerKeyRefusal, 66);
    }

    [TestMethod]
    public void Judge_IssuerKeyOf1024Bits_IsExit60WithVerifyResult67()
    {
        using var weakIntermediate = new Pki(intermediateKeyBits: 1024);
        using var weakRoot = new Pki(rootKeyBits: 1024);

        AssertRefused(Judge(weakIntermediate, new TlsClientOptions()), IssuerKeyRefusal, 67);
        AssertRefused(Judge(weakRoot, new TlsClientOptions()), IssuerKeyRefusal, 67);
    }

    [TestMethod]
    public void Judge_Sha1SignatureBelowTheRoot_IsExit60WithVerifyResult68()
    {
        using var server = new Pki(serverSignature: Sha1);
        using var intermediate = new Pki(intermediateSignature: Sha1);

        AssertRefused(Judge(server, new TlsClientOptions()), SignatureRefusal, 68);
        AssertRefused(Judge(intermediate, new TlsClientOptions()), SignatureRefusal, 68);
    }

    [TestMethod]
    public void Judge_Sha1SignatureOfTheTrustAnchorItself_IsAccepted()
    {
        using var root = new Pki(rootSignature: Sha1);
        using var intermediate = new Pki(intermediateSignature: Sha1);

        AssertAccepted(Judge(root, new TlsClientOptions()));
        AssertAccepted(Judge(intermediate, new TlsClientOptions(), trusted: intermediate.Intermediate));
    }

    // The issuer the server sent is part of the chain although the trust store lists only the server's own certificate.
    [TestMethod]
    public void Judge_Sha1SignedServerCertificateListedAsItsOwnAnchorBesideItsIssuer_IsExit60WithVerifyResult68()
    {
        using var pki = new Pki(serverSignature: Sha1);

        AssertRefused(Judge(pki, new TlsClientOptions(), trusted: pki.Server), SignatureRefusal, 68);
    }

    [TestMethod]
    [DataRow("DEFAULT@SECLEVEL=0", null, null, null)]
    [DataRow("DEFAULT@SECLEVEL=1", null, SignatureRefusal, null)]
    [DataRow("DEFAULT@SECLEVEL=2", ServerKeyRefusal, SignatureRefusal, null)]
    [DataRow("DEFAULT@SECLEVEL=3", ServerKeyRefusal, ServerKeyRefusal, ServerKeyRefusal)]
    [DataRow("DEFAULT", ServerKeyRefusal, SignatureRefusal, null)]
    public void Judge_CiphersNamingASecurityLevel_HoldsTheChainToIt(string ciphers, string? serverKeyOf1024Bits, string? sha1Signature, string? strongChain)
    {
        using var weakKey = new Pki(serverKeyBits: 1024);
        using var weakSignature = new Pki(serverSignature: Sha1);
        using var strong = new Pki();
        var options = new TlsClientOptions(Ciphers: ciphers);

        Assert.AreEqual(serverKeyOf1024Bits, Judge(weakKey, options).Failure?.Message);
        Assert.AreEqual(sha1Signature, Judge(weakSignature, options).Failure?.Message);
        Assert.AreEqual(strongChain, Judge(strong, options).Failure?.Message);
    }

    [TestMethod]
    public void Judge_WeakServerKeyUnderInsecure_IsAcceptedAndReportsVerifyResult66()
    {
        using var pki = new Pki(serverKeyBits: 1024);

        var (observed, failure) = Judge(pki, new TlsClientOptions(Insecure: true));

        Assert.IsNull(failure);
        Assert.IsFalse(observed.Verified);
        Assert.AreEqual(66L, observed.VerifyResult);
    }

    // curl loads no trust anchor under -k, so OpenSSL never gets as far as the issuers and the signatures.
    [TestMethod]
    public void Judge_WeakIssuerOrSignatureUnderInsecure_KeepsTheChainsOwnVerifyResult()
    {
        using var pki = new Pki(intermediateKeyBits: 1024, serverSignature: Sha1);
        var insecure = new TlsClientOptions(Insecure: true);

        var (observed, failure) = Judge(pki, insecure, SslPolicyErrors.RemoteCertificateChainErrors, trusted: pki.UnrelatedRoot);

        Assert.IsNull(failure);
        Assert.AreEqual(OpenSslVerifyResult.UnableToGetIssuerCertificateLocally, observed.VerifyResult);
    }

    [TestMethod]
    public void Judge_UntrustedChain_NamesOnlyAWeakServerKeyAheadOfTheMissingIssuer()
    {
        using var weakKey = new Pki(serverKeyBits: 1024);
        using var weakSignature = new Pki(serverSignature: Sha1);
        const SslPolicyErrors untrusted = SslPolicyErrors.RemoteCertificateChainErrors;

        AssertRefused(Judge(weakKey, new TlsClientOptions(), untrusted, weakKey.UnrelatedRoot), ServerKeyRefusal, 66);
        AssertRefused(
            Judge(weakSignature, new TlsClientOptions(), untrusted, weakSignature.UnrelatedRoot),
            "SSL certificate problem: unable to get local issuer certificate",
            20);
    }

    [TestMethod]
    public void Judge_WeakSignatureAndANameThatDoesNotMatch_IsRefusedForTheSignatureInsideTheHandshake()
    {
        using var pki = new Pki(serverSignature: Sha1);

        var judged = Judge(pki, new TlsClientOptions(), SslPolicyErrors.RemoteCertificateNameMismatch, host: "other.test");

        AssertRefused(judged, SignatureRefusal, 68);
        Assert.IsFalse(judged.Observed.HostNameMismatched);
    }

    [TestMethod]
    public void Judge_WeakServerKeyAndAWrongPinnedKey_IsRefusedForTheWeakKey()
    {
        using var pki = new Pki(serverKeyBits: 1024);

        var judged = Judge(pki, new TlsClientOptions(PinnedPublicKey: "sha256//AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA="));

        AssertRefused(judged, ServerKeyRefusal, 66);
        Assert.IsFalse(judged.Observed.PinnedPublicKeyRefused);
    }

    [TestMethod]
    public void Judge_WeakChainInTheSchannelBuild_IsNotHeldToAnOpenSslLevel()
    {
        using var pki = new Pki(serverKeyBits: 1024, serverSignature: Sha1);

        AssertAccepted(Judge(pki, new TlsClientOptions(), matchesSchannelBuild: true));
    }

    [TestMethod]
    public void Judge_WithoutAChain_LeavesTheOtherVerdict()
    {
        var (_, failure) = new ServerCertificateVerification(new TlsClientOptions(), matchesSchannelBuild: false, TimeProvider.System)
            .Judge(SslPolicyErrors.RemoteCertificateNotAvailable, null, Host, [], null, []);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, failure?.ExitCode);
        Assert.IsFalse(failure!.Value.Message.Contains("too weak", StringComparison.Ordinal));
    }

    // The --capath roots stand beside the system store: the chain built there ends short of them, or never reaches them.
    [TestMethod]
    public void Judge_ChainToACapathRoot_IsHeldToTheLevelUpToThatRoot()
    {
        using var weakRootKey = new Pki(rootKeyBits: 1024);
        using var weakRootSignature = new Pki(rootSignature: Sha1);

        var weak = Judge(weakRootKey, new TlsClientOptions(), trusted: weakRootKey.UnrelatedRoot, beside: [weakRootKey.Root]);
        var sound = Judge(weakRootSignature, new TlsClientOptions(), trusted: weakRootSignature.UnrelatedRoot, beside: [weakRootSignature.Root]);
        var unreached = Judge(weakRootKey, new TlsClientOptions(), beside: [weakRootKey.UnrelatedRoot]);

        AssertRefused(weak, IssuerKeyRefusal, 67);
        AssertAccepted(sound);
        AssertRefused(unreached, IssuerKeyRefusal, 67);
    }

    [TestMethod]
    public void ForProxy_KeepsTheSecurityLevel()
    {
        var verification = new ServerCertificateVerification(new TlsClientOptions(Ciphers: "ALL@SECLEVEL=1"), matchesSchannelBuild: false, TimeProvider.System);

        Assert.AreEqual(1, verification.SecurityLevel);
        Assert.AreEqual(4, new ServerCertificateVerification(new TlsClientOptions(), false, TimeProvider.System) { SecurityLevel = 4 }.ForProxy().SecurityLevel);
    }

    [TestMethod]
    public void Verify_WeakServerKey_IsRefusedInTheHandshakeWithABadCertificateAlert()
    {
        using var pki = new Pki(serverKeyBits: 1024);
        var policy = new X509ChainPolicy { TrustMode = X509ChainTrustMode.CustomRootTrust, RevocationMode = X509RevocationMode.NoCheck };
        policy.CustomTrustStore.Add(pki.Root);
        var verifier = new HandBuiltCertificateVerifier(
            new ServerCertificateVerification(new TlsClientOptions(), matchesSchannelBuild: false, TimeProvider.System), policy, [], null, Host)
        {
            DefersRejectionUntilHandshakeEnds = true,
        };

        var verdict = verifier.Verify(new ServerCertificateChain([pki.Server.RawData, pki.Intermediate.RawData], Host, null));

        Assert.IsFalse(verdict.IsAccepted);
        Assert.AreEqual((CurlExitCode.PeerFailedVerification, ServerKeyRefusal), ((CurlExitCode, string))verdict.Rejection!);
        Assert.AreEqual(TlsAlertDescription.BadCertificate, verifier.AlertRefusingChainInHandshake);
    }

    [TestMethod]
    [DataRow(null, 2)]
    [DataRow("DEFAULT", 2)]
    [DataRow("DEFAULT@SECLEVEL=0", 0)]
    [DataRow("DEFAULT @SECLEVEL=1", 1)]
    [DataRow("DEFAULT:HIGH@SECLEVEL=0", 0)]
    [DataRow("ECDHE-RSA-AES128-GCM-SHA256@SECLEVEL=1", 1)]
    [DataRow("DEFAULT:@SECLEVEL=1:@SECLEVEL=3", 3)]
    [DataRow("DEFAULT@SECLEVEL=2@SECLEVEL=0", 2)]
    [DataRow("DEFAULT:NOSUCHALIAS@SECLEVEL=0", 2)]
    [DataRow("DEFAULT@STRENGTH@SECLEVEL=0", 2)]
    public void Of_CipherString_IsTheLevelOfItsLastAppliedCommand(string? ciphers, int expected) =>
        Assert.AreEqual(expected, OpenSslSecurityLevel.Of(new TlsClientOptions(Ciphers: ciphers)));

    [TestMethod]
    public void Of_CipherStringUnderATls13Minimum_IsTheDefault() =>
        Assert.AreEqual(2, OpenSslSecurityLevel.Of(new TlsClientOptions(Ciphers: "DEFAULT@SECLEVEL=0", MinimumVersion: TlsVersion.Tls13)));

    // The system's openssl.cnf at CipherString = DEFAULT:@SECLEVEL=3 (BL-7301, ADR-1879).
    [TestMethod]
    [DataRow(null, TlsVersion.SystemDefault, 3)]
    [DataRow("DEFAULT", TlsVersion.SystemDefault, 3)]
    [DataRow("DEFAULT:@SECLEVEL=2", TlsVersion.SystemDefault, 2)]
    [DataRow("DEFAULT:@SECLEVEL=1", TlsVersion.Tls13, 3)]
    public void Judge_UnderASystemPolicy_HoldsAChainToItsLevelUntilCiphersNamesAnother(string? ciphers, TlsVersion minimum, int level)
    {
        string directory = Directory.CreateTempSubdirectory("curl-system-level-").FullName;
        var policy = OpenSslSystemPolicyTests.PolicyIn(directory, "CipherString = DEFAULT:@SECLEVEL=3");
        Directory.Delete(directory, recursive: true);
        var options = new TlsClientOptions(Ciphers: ciphers, MinimumVersion: minimum) { SystemPolicy = policy };
        using var pki = new Pki();

        var judged = Judge(pki, options);

        Assert.AreEqual(level, OpenSslSecurityLevel.Of(options));
        if (level == 3)
        {
            AssertRefused(judged, ServerKeyRefusal, 66);
        }
        else
        {
            AssertAccepted(judged);
        }
    }

    private static void AssertRefused((PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) judged, string message, long verifyResult)
    {
        Assert.AreEqual((CurlExitCode.PeerFailedVerification, message), judged.Failure);
        Assert.IsFalse(judged.Observed.Verified);
        Assert.AreEqual(verifyResult, judged.Observed.VerifyResult);
    }

    private static void AssertAccepted((PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) judged)
    {
        Assert.IsNull(judged.Failure);
        Assert.IsTrue(judged.Observed.Verified);
        Assert.AreEqual(OpenSslVerifyResult.Ok, judged.Observed.VerifyResult);
    }

    private static (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) Judge(
        Pki pki,
        TlsClientOptions options,
        SslPolicyErrors errors = SslPolicyErrors.None,
        X509Certificate2? trusted = null,
        X509Certificate2Collection? beside = null,
        string host = Host,
        bool matchesSchannelBuild = false)
    {
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.DisableCertificateDownloads = true;
        chain.ChainPolicy.CustomTrustStore.Add(trusted ?? pki.Root);
        chain.ChainPolicy.ExtraStore.Add(pki.Intermediate);
        chain.Build(pki.Server);
        return new ServerCertificateVerification(options, matchesSchannelBuild, TimeProvider.System)
            .Judge(errors, chain, host, beside ?? [], null, [pki.Server.RawData, pki.Intermediate.RawData]);
    }

    // A root, an intermediate and a server certificate, all 2048-bit RSA signed with SHA-256 but where a test asks for less.
    private sealed class Pki : IDisposable
    {
        private readonly RSA _rootKey;
        private readonly RSA _intermediateKey;
        private readonly RSA _serverKey;

        internal Pki(
            int rootKeyBits = 2048,
            int intermediateKeyBits = 2048,
            int serverKeyBits = 2048,
            HashAlgorithmName? rootSignature = null,
            HashAlgorithmName? intermediateSignature = null,
            HashAlgorithmName? serverSignature = null)
        {
            _rootKey = RSA.Create(rootKeyBits);
            _intermediateKey = RSA.Create(intermediateKeyBits);
            _serverKey = RSA.Create(serverKeyBits);
            Root = Issue(Authority("CN=level root", _rootKey), new X500DistinguishedName("CN=level root"), _rootKey, rootSignature ?? Sha256);
            UnrelatedRoot = Issue(Authority("CN=unrelated root", _rootKey), new X500DistinguishedName("CN=unrelated root"), _rootKey, Sha256);
            Intermediate = Issue(Authority("CN=level intermediate", _intermediateKey), Root.SubjectName, _rootKey, intermediateSignature ?? Sha256);
            var server = new CertificateRequest("CN=" + Host, _serverKey, Sha256, RSASignaturePadding.Pkcs1);
            var names = new SubjectAlternativeNameBuilder();
            names.AddDnsName(Host);
            server.CertificateExtensions.Add(names.Build());
            Server = Issue(server, Intermediate.SubjectName, _intermediateKey, serverSignature ?? Sha256);
        }

        internal X509Certificate2 Root { get; }

        internal X509Certificate2 UnrelatedRoot { get; }

        internal X509Certificate2 Intermediate { get; }

        internal X509Certificate2 Server { get; }

        public void Dispose()
        {
            Root.Dispose();
            UnrelatedRoot.Dispose();
            Intermediate.Dispose();
            Server.Dispose();
            _rootKey.Dispose();
            _intermediateKey.Dispose();
            _serverKey.Dispose();
        }

        private static X509Certificate2 Issue(CertificateRequest request, X500DistinguishedName issuer, RSA issuerKey, HashAlgorithmName digest) =>
            request.Create(issuer, new RsaGenerator(issuerKey, digest), DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1), RandomNumberGenerator.GetBytes(8));

        private static CertificateRequest Authority(string subject, RSA key)
        {
            var request = new CertificateRequest(subject, key, Sha256, RSASignaturePadding.Pkcs1);
            request.CertificateExtensions.Add(new X509BasicConstraintsExtension(certificateAuthority: true, hasPathLengthConstraint: false, 0, critical: true));
            return request;
        }
    }

    // Signs over SHA-1 too, which .NET's own generator refuses to.
    private sealed class RsaGenerator(RSA key, HashAlgorithmName digest) : X509SignatureGenerator
    {
        public override byte[] GetSignatureAlgorithmIdentifier(HashAlgorithmName hashAlgorithm)
        {
            var writer = new AsnWriter(AsnEncodingRules.DER);
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(digest == Sha1 ? "1.2.840.113549.1.1.5" : "1.2.840.113549.1.1.11");
                writer.WriteNull();
            }

            return writer.Encode();
        }

        public override byte[] SignData(byte[] data, HashAlgorithmName hashAlgorithm) =>
            key.SignData(data, digest, RSASignaturePadding.Pkcs1);

        protected override PublicKey BuildPublicKey() => PublicKey.CreateFromSubjectPublicKeyInfo(key.ExportSubjectPublicKeyInfo(), out _);
    }
}
