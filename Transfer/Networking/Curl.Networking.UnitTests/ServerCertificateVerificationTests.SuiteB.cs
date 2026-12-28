using System.Formats.Asn1;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The chain Suite B refuses, with the exit codes and verify results curl 8.24.0 on OpenSSL 3.5.10 gave for the same
/// chains (BL-7513).
/// </summary>
[TestClass]
public sealed class ServerCertificateVerificationSuiteBTests
{
    private const string Rsa = "rsa";

    private const string P256 = "p256";

    private const string P384 = "p384";

    private const string P521 = "p521";

    [TestMethod]
    [DataRow("SUITEB128", P256, P256, 256, null, DisplayName = "P-256 throughout")]
    [DataRow("SUITEB192", P384, P384, 384, null, DisplayName = "P-384 throughout, 192")]
    [DataRow("SUITEB128", P384, P256, 384, null, DisplayName = "P-384 signs P-256")]
    [DataRow("SUITEB128C2", P384, P256, 384, null, DisplayName = "P-384 signs P-256, C2")]
    [DataRow("SUITEB128", Rsa, P256, 256, 57, DisplayName = "RSA issuer")]
    [DataRow("SUITEB128ONLY", Rsa, P256, 256, 57, DisplayName = "RSA issuer, ONLY")]
    [DataRow("SUITEB128", P521, P256, 512, 58, DisplayName = "P-521 issuer")]
    [DataRow("SUITEB128ONLY", P521, P256, 512, 58, DisplayName = "P-521 issuer, ONLY")]
    [DataRow("SUITEB128", P384, P256, 256, 59, DisplayName = "P-384 signs with SHA-256")]
    [DataRow("SUITEB128", P256, P256, 384, 59, DisplayName = "P-256 signs with SHA-384")]
    [DataRow("SUITEB192", P256, P384, 256, 60, DisplayName = "P-256 issuer in 192")]
    [DataRow("SUITEB128ONLY", P384, P256, 384, 60, DisplayName = "P-384 issuer in 128 ONLY")]
    [DataRow("SUITEB128", P256, P384, 256, 61, DisplayName = "P-256 signs P-384")]
    public void Judge_AChainUnderSuiteB_GivesCurlsVerifyResult(string mode, string issuerKey, string leafKey, int digestBits, int? expected)
    {
        var (observed, failure) = Judge(mode, issuerKey, leafKey, digestBits);

        Assert.AreEqual(expected is not null, failure is not null);
        if (expected is not null)
        {
            Assert.AreEqual(expected, (int?)observed.VerifyResult);
            Assert.AreEqual(
                (CurlExitCode.PeerFailedVerification, "SSL certificate problem: " + OpenSslSuiteBChain.ErrorText(expected.Value)),
                failure);
        }
    }

    [TestMethod]
    [DataRow(Rsa, DisplayName = "RSA chain")]
    [DataRow(P521, DisplayName = "P-521 issuer")]
    public void Judge_ARefusedChainUnderInsecure_ReportsTheMissingIssuer(string issuerKey)
    {
        var (observed, failure) = Judge("SUITEB128", issuerKey, P256, 256, insecure: true);

        Assert.IsNull(failure);
        Assert.IsFalse(observed.VerifyResult is >= 56 and <= 61);
    }

    [TestMethod]
    [DataRow(56, "certificate version invalid")]
    [DataRow(57, "invalid public key algorithm")]
    [DataRow(58, "invalid ECC curve")]
    [DataRow(59, "invalid signature algorithm")]
    [DataRow(60, "curve not allowed for this LOS")]
    [DataRow(61, "cannot sign P-384 with P-256")]
    public void ErrorText_EachSuiteBResult_IsOpenSsls(int verifyResult, string text) =>
        Assert.AreEqual("Suite B: " + text, OpenSslSuiteBChain.ErrorText(verifyResult));

    [TestMethod]
    public void Refusal_NoCertificates_IsNone() =>
        Assert.IsNull(new OpenSslSuiteBChain(OpenSslSuiteB.NamedBy("SUITEB128")!).Refusal([]));

    [TestMethod]
    public void Refusal_AVersionOneCertificate_IsRefused()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=v1", key, HashAlgorithmName.SHA256);
        using var versionThree = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var certificate = X509CertificateLoader.LoadCertificate(WithoutVersion(versionThree.RawData));

        Assert.AreEqual(56L, new OpenSslSuiteBChain(OpenSslSuiteB.NamedBy("SUITEB128")!).Refusal([certificate]));
    }

    // A version 1 certificate is a version 3 one without its [0] version field; .NET writes none. Its signature no
    // longer verifies, which the check does not look at.
    private static byte[] WithoutVersion(byte[] der)
    {
        var certificate = new AsnReader(der, AsnEncodingRules.DER).ReadSequence();
        var signed = certificate.ReadSequence();
        signed.ReadEncodedValue();
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            using (writer.PushSequence())
            {
                while (signed.HasData)
                {
                    writer.WriteEncodedValue(signed.ReadEncodedValue().Span);
                }
            }

            while (certificate.HasData)
            {
                writer.WriteEncodedValue(certificate.ReadEncodedValue().Span);
            }
        }

        return writer.Encode();
    }

    private static (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) Judge(
        string mode, string issuerKey, string leafKey, int digestBits, bool insecure = false)
    {
        var now = DateTimeOffset.UtcNow;
        var digest = digestBits == 256 ? HashAlgorithmName.SHA256 : digestBits == 384 ? HashAlgorithmName.SHA384 : HashAlgorithmName.SHA512;
        using var issuerPrivateKey = NewKey(issuerKey);
        var issuerRequest = Request("CN=Suite B Issuer", issuerPrivateKey, digest);
        issuerRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using var issuer = issuerRequest.CreateSelfSigned(now.AddDays(-2), now.AddDays(2));
        using var leafPrivateKey = NewKey(leafKey);
        var leafRequest = Request("CN=localhost", leafPrivateKey, digest);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        leafRequest.CertificateExtensions.Add(names.Build());
        var generator = issuerPrivateKey is RSA rsa
            ? X509SignatureGenerator.CreateForRSA(rsa, RSASignaturePadding.Pkcs1)
            : X509SignatureGenerator.CreateForECDsa((ECDsa)issuerPrivateKey);
        using var leaf = leafRequest.Create(issuer.SubjectName, generator, now.AddDays(-1), now.AddDays(1), [1, 2, 3, 4]);
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(issuer);
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.DisableCertificateDownloads = true;
        chain.Build(leaf);
        var options = new TlsClientOptions(Ciphers: mode, Insecure: insecure);
        var verification = new ServerCertificateVerification(options, false, TimeProvider.System);
        return verification.Judge(SslPolicyErrors.None, chain, "localhost", [], null, [leaf.RawData]);
    }

    private static AsymmetricAlgorithm NewKey(string kind) => kind switch
    {
        Rsa => RSA.Create(2048),
        P256 => ECDsa.Create(ECCurve.NamedCurves.nistP256),
        P384 => ECDsa.Create(ECCurve.NamedCurves.nistP384),
        _ => ECDsa.Create(ECCurve.NamedCurves.nistP521),
    };

    private static CertificateRequest Request(string subject, AsymmetricAlgorithm key, HashAlgorithmName digest) =>
        key is RSA rsa
            ? new CertificateRequest(subject, rsa, digest, RSASignaturePadding.Pkcs1)
            : new CertificateRequest(subject, (ECDsa)key, digest);
}
