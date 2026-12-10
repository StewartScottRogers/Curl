using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;
using Curl.Testing;
using Curl.Tls;

using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// Pins fitness finding STD-326 (BL-6479): curl's Schannel build refuses, in the handshake, a
/// server that sent a certificate signed over MD5, MD4 or MD2 - its own or an intermediate - with
/// exit 35 <c>SEC_E_INVALID_TOKEN</c>, whatever <c>-k</c> or <c>--cacert</c> say, while a
/// self-issued root signed over MD5 and chains signed over SHA-1 or SHA-256 go on to be judged
/// (measured with Windows' curl 8.23.0). The hand-built client's verifier did not refuse them.
/// </summary>
[TestClass]
public sealed class FitnessStd326Tests
{
    private const string Md2WithRsa = "1.2.840.113549.1.1.2";
    private const string Md4WithRsa = "1.2.840.113549.1.1.3";
    private const string Md5WithRsa = "1.2.840.113549.1.1.4";
    private const string Sha1WithRsa = "1.2.840.113549.1.1.5";
    private const string Sha256WithRsa = "1.2.840.113549.1.1.11";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(Md5WithRsa)]
    [DataRow(Md4WithRsa)]
    [DataRow(Md2WithRsa)]
    public void Verify_InSchannelBuildWithLeafSignedOverBrokenDigest_RejectsItWithExit35InvalidToken(string signatureAlgorithm)
    {
        using var root = SelfIssued("CN=STD-326 Root", Sha256WithRsa);
        using var leaf = IssuedBy(root, "CN=localhost", signatureAlgorithm);
        Diagnostics.Arrange("leaf signature algorithm", signatureAlgorithm);

        var verdict = Verifier(refusesBrokenDigestSignatures: true).Verify(Chain(leaf));

        AssertRejectedAsInvalidToken(verdict);
    }

    [TestMethod]
    public void Verify_InSchannelBuildWithIntermediateSignedOverMd5_RejectsItWithExit35InvalidToken()
    {
        using var root = SelfIssued("CN=STD-326 Root", Sha256WithRsa);
        using var intermediate = IssuedBy(root, "CN=STD-326 Intermediate", Md5WithRsa);
        using var leaf = IssuedBy(intermediate, "CN=localhost", Sha256WithRsa);
        Diagnostics.Arrange("chain", "SHA-256 leaf, MD5 intermediate");

        var verdict = Verifier(refusesBrokenDigestSignatures: true).Verify(Chain(leaf, intermediate));

        AssertRejectedAsInvalidToken(verdict);
    }

    [TestMethod]
    public void Verify_InSchannelBuildWithMd5LeafWhileDeferringRejections_RejectsItInTheHandshake()
    {
        using var root = SelfIssued("CN=STD-326 Root", Sha256WithRsa);
        using var leaf = IssuedBy(root, "CN=localhost", Md5WithRsa);
        var verifier = Verifier(refusesBrokenDigestSignatures: true, new TlsClientOptions(), defersRejectionUntilHandshakeEnds: true);

        var verdict = verifier.Verify(Chain(leaf));

        AssertRejectedAsInvalidToken(verdict);
        Diagnostics.Assert("deferred rejection", "none", verifier.DeferredRejection?.ToString() ?? "none");
        Assert.IsNull(verifier.DeferredRejection);
    }

    [TestMethod]
    [DataRow(Sha256WithRsa)]
    [DataRow(Sha1WithRsa)]
    public void Verify_InSchannelBuildWithLeafSignedOverShaUnderInsecure_AcceptsIt(string signatureAlgorithm)
    {
        using var root = SelfIssued("CN=STD-326 Root", Sha256WithRsa);
        using var leaf = IssuedBy(root, "CN=localhost", signatureAlgorithm);
        Diagnostics.Arrange("leaf signature algorithm", signatureAlgorithm);

        var verdict = Verifier(refusesBrokenDigestSignatures: true).Verify(Chain(leaf));

        Diagnostics.Act("accepted", verdict.IsAccepted);
        Diagnostics.Assert("accepted", true, verdict.IsAccepted);
        Assert.IsTrue(verdict.IsAccepted);
    }

    [TestMethod]
    public void Verify_InSchannelBuildWithSelfIssuedMd5RootSentUnderInsecure_AcceptsIt()
    {
        using var root = SelfIssued("CN=STD-326 MD5 Root", Md5WithRsa);
        using var leaf = IssuedBy(root, "CN=localhost", Sha256WithRsa);
        Diagnostics.Arrange("chain", "SHA-256 leaf, self-issued MD5 root");

        var verdict = Verifier(refusesBrokenDigestSignatures: true).Verify(Chain(leaf, root));

        Diagnostics.Act("accepted", verdict.IsAccepted);
        Diagnostics.Assert("accepted", true, verdict.IsAccepted);
        Assert.IsTrue(verdict.IsAccepted);
    }

    [TestMethod]
    public void Verify_InOpenSslBuildWithMd5LeafUnderInsecure_LeavesItToTheChainJudgement()
    {
        using var root = SelfIssued("CN=STD-326 Root", Sha256WithRsa);
        using var leaf = IssuedBy(root, "CN=localhost", Md5WithRsa);
        Diagnostics.Arrange("build", "OpenSSL (no broken-digest refusal)");

        var verdict = Verifier(refusesBrokenDigestSignatures: false).Verify(Chain(leaf));

        Diagnostics.Act("accepted", verdict.IsAccepted);
        Diagnostics.Assert("accepted", true, verdict.IsAccepted);
        Assert.IsTrue(verdict.IsAccepted);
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

    private const string ExpectedMessage =
        "schannel: next InitializeSecurityContext failed: SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid";

    // -k by default, so only the broken-digest refusal can reject the chain.
    private static HandBuiltCertificateVerifier Verifier(bool refusesBrokenDigestSignatures, TlsClientOptions? options = null, bool defersRejectionUntilHandshakeEnds = false) =>
        new(new ServerCertificateVerification(options ?? new TlsClientOptions(Insecure: true), refusesBrokenDigestSignatures, TimeProvider.System), null, [], null, "localhost")
        {
            RefusesBrokenDigestSignatures = refusesBrokenDigestSignatures,
            DefersRejectionUntilHandshakeEnds = defersRejectionUntilHandshakeEnds,
        };

    private static ServerCertificateChain Chain(params X509Certificate2[] sent) =>
        new([.. sent.Select(certificate => certificate.RawData)], "localhost", null);

    private static X509Certificate2 SelfIssued(string subject, string signatureAlgorithm)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        var notBefore = DateTimeOffset.UtcNow.AddDays(-1);
        using var signed = request.Create(request.SubjectName, new LabelledSignatureGenerator(key, signatureAlgorithm), notBefore, notBefore.AddDays(30), [1]);
        return signed.CopyWithPrivateKey(key);
    }

    private static X509Certificate2 IssuedBy(X509Certificate2 issuer, string subject, string signatureAlgorithm)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var notBefore = DateTimeOffset.UtcNow.AddDays(-1);
        using var issuerKey = issuer.GetRSAPrivateKey()!;
        using var signed = request.Create(issuer.SubjectName, new LabelledSignatureGenerator(issuerKey, signatureAlgorithm), notBefore, notBefore.AddDays(29), [2]);
        return signed.CopyWithPrivateKey(key);
    }

    // Names the signature algorithm the certificate claims and signs its contents over SHA-256:
    // the refusal reads only the algorithm, and not every platform signs over MD2 or MD4.
    private sealed class LabelledSignatureGenerator(RSA key, string signatureAlgorithm) : X509SignatureGenerator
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

        public override byte[] SignData(byte[] data, HashAlgorithmName hashAlgorithm) =>
            key.SignData(data, signatureAlgorithm == Md5WithRsa ? HashAlgorithmName.MD5 : HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        protected override PublicKey BuildPublicKey() => PublicKey.CreateFromSubjectPublicKeyInfo(key.ExportSubjectPublicKeyInfo(), out _);
    }
}
