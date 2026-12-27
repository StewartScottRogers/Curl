using System.Formats.Asn1;
using System.Numerics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Curl.Cryptography;
using Curl.Protocol.Abstractions;
using ServerCertificateChain = Curl.Tls.ServerCertificateChain;
using TlsAlertDescription = Curl.Tls.TlsAlertDescription;

namespace Curl.Networking;

/// <summary>The connect errors curl 8.24.0 on OpenSSL 4.1.1 gives for a wrongly signed chain (BL-7223).</summary>
[TestClass]
public sealed class OpenSslSignatureFailureTests
{
    private const string Prefix = "TLS connect error: error:";
    private const string Sha256WithRsaOid = "1.2.840.113549.1.1.11";

    [TestMethod]
    public void MessageOf_AnEcdsaIssuerWithAnotherKey_IsTheProvidersFailure()
    {
        using var signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var root = Root(signer);
        using var impostor = Root(other);
        using var leaf = Leaf(root);

        Assert.AreEqual(Prefix + "030000EA:digital envelope routines::provider signature failure", OpenSslSignatureFailure.MessageOf(leaf, impostor));
    }

    // What an RSA signature decrypts to under another key is chance, so each block is made, not drawn: a public exponent
    // of 1 leaves the signature as it is. Each error is curl 8.24.0's on OpenSSL 4.1.1 for that block (BL-7244).
    [TestMethod]
    [DataRow("8000", 0x00, "0200008A:rsa routines::invalid padding", DisplayName = "first octet not 00")]
    [DataRow("0002", 0x00, "0200006A:rsa routines::block type is not 01", DisplayName = "second octet not 01")]
    [DataRow("000105", 0x00, "02000066:rsa routines::bad fixed header decrypt", DisplayName = "fill not FF")]
    [DataRow("0001", 0xFF, "02000071:rsa routines::null before block missing", DisplayName = "fill never ends")]
    [DataRow("0001FFFFFFFFFFFFFF", 0x00, "02000067:rsa routines::bad pad byte count", DisplayName = "seven octets of fill")]
    [DataRow("0001FFFFFFFFFFFFFFFF", 0x00, "02000068:rsa routines::bad signature", DisplayName = "eight octets of fill")]
    public void RsaMessageOf_APkcs1Block_NamesTheFirstCheckItFails(string start, int fill, string expected)
    {
        var block = new byte[256];
        Array.Fill(block, (byte)fill);
        Convert.FromHexString(start).CopyTo(block.AsSpan());

        var message = OpenSslSignatureFailure.RsaMessageOf(KeyLeavingTheSignatureAsItIs(2048), isPss: false, null, block);

        Assert.AreEqual(Prefix + expected, message);
        Assert.IsTrue(OpenSslSignatureFailure.Is(message));
    }

    [TestMethod]
    [DataRow(2048, 0x80, 0xBC, "02000085:rsa routines::first octet invalid", DisplayName = "a bit above the encoding")]
    [DataRow(2041, 0x01, 0xBC, "02000085:rsa routines::first octet invalid", DisplayName = "an octet above the encoding")]
    [DataRow(2048, 0x7F, 0xBD, "02000086:rsa routines::last octet invalid", DisplayName = "no trailer")]
    public void RsaMessageOf_APssBlockWithAWrongEnd_NamesTheOctet(int modulusBits, int first, int last, string expected)
    {
        var block = new byte[256];
        block[0] = (byte)first;
        block[^1] = (byte)last;

        var message = OpenSslSignatureFailure.RsaMessageOf(KeyLeavingTheSignatureAsItIs(modulusBits), isPss: true, RsaPssSignatureParameters.Read(PssParameters(32)), block);

        Assert.AreEqual(Prefix + expected, message);
        Assert.IsTrue(OpenSslSignatureFailure.Is(message));
    }

    [TestMethod]
    [DataRow(2048, 32, 1, "02000068:rsa routines::bad signature", DisplayName = "the declared salt")]
    [DataRow(2041, 32, 1, "02000068:rsa routines::bad signature", DisplayName = "the declared salt, an octet above the encoding")]
    [DataRow(2048, 20, 1, "02000088:rsa routines::salt length check failed", DisplayName = "a shorter salt")]
    [DataRow(2048, 33, 1, "02000088:rsa routines::salt length check failed", DisplayName = "a longer salt")]
    [DataRow(2048, 32, 5, "02000087:rsa routines::salt length recovery failed", DisplayName = "no 01 before the salt")]
    [DataRow(2048, 32, 0, "02000087:rsa routines::salt length recovery failed", DisplayName = "only zeros")]
    public void RsaMessageOf_APssBlockWithBothEndsRight_JudgesTheSalt(int modulusBits, int saltLength, int marker, string expected)
    {
        var encoding = new byte[(modulusBits + 6) / 8];
        var maskedLength = encoding.Length - 33;
        encoding[maskedLength - 1 - saltLength] = (byte)marker;
        RsaPssVerification.ApplyMgf1Mask(encoding.AsSpan(0, maskedLength), encoding.AsSpan(maskedLength, 32), HashAlgorithmName.SHA256);
        encoding[0] &= (byte)(0xFF >> (8 * encoding.Length - (modulusBits - 1)));
        encoding[^1] = 0xBC;
        byte[] block = [.. new byte[256 - encoding.Length], .. encoding];

        var message = OpenSslSignatureFailure.RsaMessageOf(KeyLeavingTheSignatureAsItIs(modulusBits), isPss: true, RsaPssSignatureParameters.Read(PssParameters(32)), block);

        Assert.AreEqual(Prefix + expected, message);
        Assert.IsTrue(OpenSslSignatureFailure.Is(message));
    }

    [TestMethod]
    [DataRow(255, "02000086:rsa routines::last octet invalid", DisplayName = "shorter than the key")]
    [DataRow(257, "0200006C:rsa routines::data greater than mod len", DisplayName = "longer than the key")]
    public void RsaMessageOf_APssSignatureOfAnotherLength_IsRefusedForItsLengthOnlyWhenLonger(int length, string expected)
    {
        var message = OpenSslSignatureFailure.RsaMessageOf(KeyLeavingTheSignatureAsItIs(2048), isPss: true, RsaPssSignatureParameters.Read(PssParameters(32)), new byte[length]);

        Assert.AreEqual(Prefix + expected, message);
        Assert.IsTrue(OpenSslSignatureFailure.Is(message));
    }

    [TestMethod]
    [DataRow(2048, false, DisplayName = "no parameters")]
    [DataRow(256, true, DisplayName = "a key too small for the hash")]
    public void RsaMessageOf_APssBlockWhoseSaltCannotBeRead_IsABadSignature(int modulusBits, bool hasParameters)
    {
        var block = new byte[modulusBits / 8];
        block[^1] = 0xBC;

        var message = OpenSslSignatureFailure.RsaMessageOf(
            KeyLeavingTheSignatureAsItIs(modulusBits), isPss: true, hasParameters ? RsaPssSignatureParameters.Read(PssParameters(32)) : null, block);

        Assert.AreEqual(Prefix + "02000068:rsa routines::bad signature", message);
    }

    [TestMethod]
    public void MessageOf_ACertificateWhoseSignatureAlgorithmHasNoParameters_ReadsItsSignature()
    {
        using var signer = RSA.Create(2048);
        using var root = Root(signer);
        using var leaf = Leaf(root, new Sha256WithRsaWithoutParameters(signer));

        Assert.AreEqual(Prefix + "02000068:rsa routines::bad signature", OpenSslSignatureFailure.MessageOf(leaf, root));
    }

    [TestMethod]
    [DataRow(false, "02000068:rsa routines::bad signature")]
    [DataRow(true, "02000068:rsa routines::bad signature")]
    public void MessageOf_AnRsaBlockWhosePaddingReads_IsABadSignature(bool isPss, string expected)
    {
        using var signer = RSA.Create(2048);
        using var root = Root(signer);
        using var leaf = Leaf(root, isPss);

        Assert.AreEqual(Prefix + expected, OpenSslSignatureFailure.MessageOf(leaf, root));
    }


    [TestMethod]
    public void MessageOf_AChainWithAWronglySignedCertificate_JudgesItByItsIssuersKey()
    {
        using var signer = RSA.Create(2048);
        using var other = RSA.Create(3072);
        using var root = Root(signer);
        using var impostor = Root(other);
        using var leaf = Leaf(root);

        var message = OpenSslSignatureFailure.MessageOf([(leaf, true), (impostor, false), (root, false)]);

        Assert.AreEqual(Prefix + "02000077:rsa routines::wrong signature length", message);
    }

    [TestMethod]
    public void MessageOf_AnRsaIssuerOfAnotherKeySize_IsAWrongSignatureLength()
    {
        using var signer = RSA.Create(2048);
        using var other = RSA.Create(3072);
        using var root = Root(signer);
        using var impostor = Root(other);
        using var leaf = Leaf(root);

        Assert.AreEqual(Prefix + "02000077:rsa routines::wrong signature length", OpenSslSignatureFailure.MessageOf(leaf, impostor));
    }

    [TestMethod]
    public void MessageOf_ASignatureNotBelowTheModulus_IsTooLargeForIt()
    {
        using var signer = RSA.Create(2048);
        using var root = Root(signer);
        using var leaf = Leaf(root);
        var der = leaf.RawData;
        der.AsSpan(der.Length - 256).Fill(0xFF);
        using var changed = X509CertificateLoader.LoadCertificate(der);

        Assert.AreEqual(Prefix + "02000084:rsa routines::data too large for modulus", OpenSslSignatureFailure.MessageOf(changed, root));
    }

    [TestMethod]
    public void MessageOf_AChainMarkingNoCertificate_IsTheProvidersFailure()
    {
        using var chain = new X509Chain();

        Assert.AreEqual(Prefix + "030000EA:digital envelope routines::provider signature failure", OpenSslSignatureFailure.MessageOf(chain));
    }

    [TestMethod]
    public void Is_AnotherConnectError_IsFalse() =>
        Assert.IsFalse(OpenSslSignatureFailure.Is(Prefix + "0A000126:SSL routines::unexpected eof while reading"));

    // macOS's chain engine may leave the wrongly signed root out of the chain; the Judge path is pinned elsewhere.
    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)]
    [DataRow(false, false, CurlExitCode.SslConnectError, "TLS connect error: error:030000EA:digital envelope routines::provider signature failure")]
    [DataRow(false, true, CurlExitCode.PeerFailedVerification, "SSL certificate problem: certificate signature failure")]
    [DataRow(true, false, CurlExitCode.PeerFailedVerification, "schannel: ")]
    public void VerifyChain_ARootOfTheSameNameWithAnotherKey_EndsAsThatBuildsCurlDoes(bool matchesSchannelBuild, bool isOverQuic, CurlExitCode exitCode, string message)
    {
        using var signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var root = Root(signer);
        using var impostor = Root(other);
        using var leaf = Leaf(root);
        var options = new TlsClientOptions(CaCertificateBlob: Encoding.ASCII.GetBytes(impostor.ExportCertificatePem()), SkipRevocationCheck: true);

        var verdict = new ServerCertificateVerification(options, matchesSchannelBuild, TimeProvider.System) { IsOverQuic = isOverQuic }.VerifyChain([leaf.RawData], "localhost");

        Assert.AreEqual(exitCode, verdict.ExitCode);
        StringAssert.StartsWith(verdict.ErrorMessage!, message);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)]
    public void Verify_AWronglySignedChainInTheOpenSslBuild_AlertsDecryptErrorWithVerifyResultOne()
    {
        using var signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var root = Root(signer);
        using var impostor = Root(other);
        using var leaf = Leaf(root);
        var policy = new X509ChainPolicy { TrustMode = X509ChainTrustMode.CustomRootTrust, RevocationMode = X509RevocationMode.NoCheck };
        policy.CustomTrustStore.Add(impostor);
        var verifier = new HandBuiltCertificateVerifier(new ServerCertificateVerification(new TlsClientOptions(), false, TimeProvider.System), policy, [], null, "localhost");

        var verdict = verifier.Verify(new ServerCertificateChain([leaf.RawData], "localhost", null));

        Assert.IsFalse(verdict.IsAccepted);
        Assert.AreEqual(TlsAlertDescription.DecryptError, verifier.AlertRefusingChainInHandshake);
        Assert.AreEqual(OpenSslVerifyResult.Unspecified, verifier.Observed.VerifyResult);
    }

    // The modulus is the largest number of its length, so every block below it is its own decryption.
    private static RSAParameters KeyLeavingTheSignatureAsItIs(int modulusBits) => new()
    {
        Modulus = ((BigInteger.One << modulusBits) - 1).ToByteArray(isUnsigned: true, isBigEndian: true),
        Exponent = [1],
    };

    private static byte[] PssParameters(int saltLength)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 0)))
            {
                WriteSha256(writer);
            }

            using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 1)))
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier("1.2.840.113549.1.1.8");
                WriteSha256(writer);
            }

            using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 2)))
            {
                writer.WriteInteger(saltLength);
            }
        }

        return writer.Encode();
    }

    private static void WriteSha256(AsnWriter writer)
    {
        using (writer.PushSequence())
        {
            writer.WriteObjectIdentifier("2.16.840.1.101.3.4.2.1");
        }
    }

    private static X509Certificate2 Root(ECDsa key) => SelfSigned(new CertificateRequest("CN=Test CA", key, HashAlgorithmName.SHA256));

    private static X509Certificate2 Root(RSA key) => SelfSigned(new CertificateRequest("CN=Test CA", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));

    private static X509Certificate2 SelfSigned(CertificateRequest request)
    {
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(30));
    }

    // Signed by the issuer's key, with no key identifiers, so only the signature tells two roots of one name apart.
    private static X509Certificate2 Leaf(X509Certificate2 issuer, bool isPss = false)
    {
        using var rsa = issuer.GetRSAPrivateKey();
        using var ecdsa = issuer.GetECDsaPrivateKey();
        var generator = rsa is null
            ? X509SignatureGenerator.CreateForECDsa(ecdsa!)
            : X509SignatureGenerator.CreateForRSA(rsa, isPss ? RSASignaturePadding.Pss : RSASignaturePadding.Pkcs1);
        return Leaf(issuer, generator);
    }

    private static X509Certificate2 Leaf(X509Certificate2 issuer, X509SignatureGenerator generator)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        request.CertificateExtensions.Add(names.Build());
        return request.Create(issuer.SubjectName, generator, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(10), [1, 2, 3]);
    }

    private sealed class Sha256WithRsaWithoutParameters(RSA key) : X509SignatureGenerator
    {
        public override byte[] GetSignatureAlgorithmIdentifier(HashAlgorithmName hashAlgorithm)
        {
            var writer = new AsnWriter(AsnEncodingRules.DER);
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(Sha256WithRsaOid);
            }

            return writer.Encode();
        }

        public override byte[] SignData(byte[] data, HashAlgorithmName hashAlgorithm) => key.SignData(data, hashAlgorithm, RSASignaturePadding.Pkcs1);

        protected override PublicKey BuildPublicKey() => CreateForRSA(key, RSASignaturePadding.Pkcs1).PublicKey;
    }
}
