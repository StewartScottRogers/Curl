using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;
using Curl.Testing;
using Curl.Tls;

using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// Pins fitness finding STD-363 (BL-6549): curl's Schannel build exempts from its broken-digest
/// refusal only a truly self-signed certificate, so a server certificate signed over MD5 by an
/// intermediate whose name it carries as its own subject is refused with exit 35
/// <c>SEC_E_INVALID_TOKEN</c>, while a genuinely self-signed MD5 root sent in the chain is still
/// judged as before (measured by the review with Windows' curl 8.23.0). The verifier exempted every
/// certificate whose subject equalled its issuer's name.
/// </summary>
[TestClass]
public sealed class FitnessStd363Tests
{
    private const string Md4WithRsa = "1.2.840.113549.1.1.3";
    private const string Md5WithRsa = "1.2.840.113549.1.1.4";
    private const string Sha256WithRsa = "1.2.840.113549.1.1.11";
    private const string IntermediateName = "CN=R1 Int OK, O=R1 Review";

    private const string ExpectedMessage =
        "schannel: next InitializeSecurityContext failed: SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void Verify_InSchannelBuildWithMd5LeafNamedAsItsIssuingIntermediate_RejectsItWithExit35InvalidToken()
    {
        using var rootKey = RSA.Create(2048);
        using var root = Signed("CN=R1 Root", "CN=R1 Root", rootKey, rootKey, Sha256WithRsa, isAuthority: true);
        using var intermediateKey = RSA.Create(2048);
        using var intermediate = Signed(IntermediateName, root.Subject, intermediateKey, rootKey, Sha256WithRsa, isAuthority: true);
        using var leafKey = RSA.Create(2048);
        using var leaf = Signed(IntermediateName, IntermediateName, leafKey, intermediateKey, Md5WithRsa, isAuthority: false);
        Diagnostics.Arrange("leaf", "subject equals issuer name, MD5-signed by the intermediate's key");

        var verdict = Verifier().Verify(Chain(leaf, intermediate));

        AssertRejectedAsInvalidToken(verdict);
    }

    [TestMethod]
    public void Verify_InSchannelBuildWithGenuinelySelfSignedMd5RootSentInTheChain_AcceptsIt()
    {
        using var rootKey = RSA.Create(2048);
        using var md5Root = Signed("CN=R1 Root", "CN=R1 Root", rootKey, rootKey, Md5WithRsa, isAuthority: true);
        using var intermediateKey = RSA.Create(2048);
        using var intermediate = Signed(IntermediateName, md5Root.Subject, intermediateKey, rootKey, Sha256WithRsa, isAuthority: true);
        using var leafKey = RSA.Create(2048);
        using var leaf = Signed("CN=localhost", IntermediateName, leafKey, intermediateKey, Sha256WithRsa, isAuthority: false);
        Diagnostics.Arrange("chain", "SHA-256 leaf, SHA-256 intermediate, self-signed MD5 root");

        var verdict = Verifier().Verify(Chain(leaf, intermediate, md5Root));

        Diagnostics.Act("accepted", verdict.IsAccepted);
        Diagnostics.Assert("accepted", true, verdict.IsAccepted);
        Assert.IsTrue(verdict.IsAccepted);
    }

    [TestMethod]
    public void Verify_InSchannelBuildWithSelfIssuedMd4Certificate_RejectsItWithExit35InvalidToken()
    {
        using var key = RSA.Create(2048);
        using var md4 = Signed("CN=localhost", "CN=localhost", key, key, Md4WithRsa, isAuthority: false);
        Diagnostics.Arrange("certificate", "self-issued, labelled MD4 (no MD4 hash to verify it with)");

        var verdict = Verifier().Verify(Chain(md4));

        AssertRejectedAsInvalidToken(verdict);
    }

    [TestMethod]
    public void Verify_InSchannelBuildWithSelfIssuedMd5WithRsaCertificateOverAnEcdsaKey_RejectsItWithExit35InvalidToken()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256);
        var notBefore = DateTimeOffset.UtcNow.AddDays(-1);
        using var certificate = request.Create(request.SubjectName, new LabelledSignatureGenerator(data => key.SignData(data, HashAlgorithmName.SHA256), key.ExportSubjectPublicKeyInfo(), Md5WithRsa), notBefore, notBefore.AddDays(30), [3]);
        Diagnostics.Arrange("certificate", "self-issued, labelled md5WithRSAEncryption, ECDSA key");

        var verdict = Verifier().Verify(Chain(certificate));

        AssertRejectedAsInvalidToken(verdict);
    }

    private void AssertRejectedAsInvalidToken(ServerCertificateVerdict verdict)
    {
        Diagnostics.Act("accepted", verdict.IsAccepted);
        Diagnostics.Act("rejection", verdict.Rejection);
        Diagnostics.Assert("accepted", false, verdict.IsAccepted);
        Assert.IsFalse(verdict.IsAccepted);
        var (exitCode, message) = ((CurlExitCode ExitCode, string Message))verdict.Rejection!;
        Diagnostics.Assert("exit code", CurlExitCode.SslConnectError, exitCode);
        Diagnostics.Assert("message", ExpectedMessage, message);
        Assert.AreEqual(CurlExitCode.SslConnectError, exitCode);
        Assert.AreEqual(ExpectedMessage, message);
    }

    // -k, so only the broken-digest refusal can reject the chain.
    private static HandBuiltCertificateVerifier Verifier() =>
        new(new ServerCertificateVerification(new TlsClientOptions(Insecure: true), true, TimeProvider.System), null, [], null, "localhost")
        {
            RefusesBrokenDigestSignatures = true,
        };

    private static ServerCertificateChain Chain(params X509Certificate2[] sent) =>
        new([.. sent.Select(certificate => certificate.RawData)], "localhost", null);

    private static X509Certificate2 Signed(string subject, string issuer, RSA subjectKey, RSA issuerKey, string signatureAlgorithm, bool isAuthority)
    {
        var request = new CertificateRequest(subject, subjectKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(isAuthority, false, 0, true));
        var hash = signatureAlgorithm == Md5WithRsa ? HashAlgorithmName.MD5 : HashAlgorithmName.SHA256;
        var generator = new LabelledSignatureGenerator(
            data => issuerKey.SignData(data, hash, RSASignaturePadding.Pkcs1),
            subjectKey.ExportSubjectPublicKeyInfo(),
            signatureAlgorithm);
        var notBefore = DateTimeOffset.UtcNow.AddDays(-1);
        return request.Create(new X500DistinguishedName(issuer), generator, notBefore, notBefore.AddDays(30), [(byte)(isAuthority ? 1 : 2)]);
    }

    // Names the signature algorithm the certificate claims and signs its contents with the given signer
    // (over MD5 for MD5 and over SHA-256 otherwise: not every platform signs over MD4).
    private sealed class LabelledSignatureGenerator(Func<byte[], byte[]> sign, byte[] subjectPublicKeyInfo, string signatureAlgorithm) : X509SignatureGenerator
    {
        public override byte[] GetSignatureAlgorithmIdentifier(HashAlgorithmName hashAlgorithm)
        {
            var writer = new AsnWriter(AsnEncodingRules.DER);
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(signatureAlgorithm);
                writer.WriteNull();
            }

            return writer.Encode();
        }

        public override byte[] SignData(byte[] data, HashAlgorithmName hashAlgorithm) => sign(data);

        protected override PublicKey BuildPublicKey() => PublicKey.CreateFromSubjectPublicKeyInfo(subjectPublicKeyInfo, out _);
    }
}
