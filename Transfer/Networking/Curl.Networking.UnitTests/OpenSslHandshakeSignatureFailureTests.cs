using System.Formats.Asn1;
using System.Security.Cryptography;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// The connect errors curl 8.24.0 on OpenSSL 3.5.10 gives for a server's signature on a CertificateVerify or a ServerKeyExchange
/// that does not verify, by the kind of key (BL-7431, ADR-1994; measured with a server on the same computer).
/// </summary>
[TestClass]
public sealed class OpenSslHandshakeSignatureFailureTests
{
    private const string RsaEncryption = "1.2.840.113549.1.1.1";
    private const string RsassaPss = "1.2.840.113549.1.1.10";
    private const string EcPublicKey = "1.2.840.10045.2.1";
    private const string Dsa = "1.2.840.10040.4.1";
    private const string Ed25519 = "1.3.101.112";
    private const string Ed448 = "1.3.101.113";
    private const string MlDsa65 = "2.16.840.1.101.3.4.3.18";

    private const string ProviderSignatureFailure = "030000EA:digital envelope routines::provider signature failure";
    private const string UnreadableSignature = "0A00007B:SSL routines::bad signature";
    private const string P256 = "1.2.840.10045.3.1.7";
    private const string P521 = "1.3.132.0.35";
    private const string P256Order = "00FFFFFFFF00000000FFFFFFFFFFFFFFFFBCE6FAADA7179E84F3B9CAC2FC632551";

    private const string EllipticCurveBadSignature = "0800009C:elliptic curve routines::bad signature";
    private const string BadRsaSignature = "02000068:rsa routines::bad signature";

    [TestMethod]
    [DataRow(EcPublicKey, "3006020101020102", ProviderSignatureFailure, DisplayName = "ECDSA, r and s")]
    [DataRow(EcPublicKey, "", ProviderSignatureFailure, DisplayName = "ECDSA, empty")]
    [DataRow(EcPublicKey, "0000000000000000", UnreadableSignature, DisplayName = "ECDSA, no SEQUENCE")]
    [DataRow(EcPublicKey, "300602010102", UnreadableSignature, DisplayName = "ECDSA, cut short")]
    [DataRow(EcPublicKey, "300602010102010200", UnreadableSignature, DisplayName = "ECDSA, a byte too many")]
    [DataRow(EcPublicKey, "30080201010201020500", UnreadableSignature, DisplayName = "ECDSA, a third value")]
    [DataRow(Dsa, "3006020101020102", ProviderSignatureFailure, DisplayName = "DSA, r and s")]
    [DataRow(Dsa, "FFFFFFFF", UnreadableSignature, DisplayName = "DSA, no SEQUENCE")]
    [DataRow(Ed25519, "00", ProviderSignatureFailure, DisplayName = "Ed25519, too short")]
    [DataRow(Ed448, "00", ProviderSignatureFailure, DisplayName = "Ed448, too short")]
    [DataRow(MlDsa65, "00", ProviderSignatureFailure, DisplayName = "ML-DSA-65, too short")]
    [DataRow(RsaEncryption, "00", ProviderSignatureFailure, DisplayName = "an RSA key the platform refuses")]
    public void OpenSslHandBuiltHandshakeFailure_AWrongSignature_IsTheFirstErrorForThatKindOfKey(string keyOid, string signature, string expected) =>
        AssertWorded(expected, new TlsRefusedSignature(new TlsCertificatePublicKey(keyOid, null, [], []), null, Convert.FromHexString(signature)));

    [TestMethod]
    [DataRow(P256, "00", "01", EllipticCurveBadSignature, DisplayName = "r is 0")]
    [DataRow(P256, "01", "00", EllipticCurveBadSignature, DisplayName = "s is 0")]
    [DataRow(P256, P256Order, "01", EllipticCurveBadSignature, DisplayName = "r is the group's order")]
    [DataRow(P256, "01", P256Order, EllipticCurveBadSignature, DisplayName = "s is the group's order")]
    [DataRow(P256, "01", "01", ProviderSignatureFailure, DisplayName = "both are 1")]
    [DataRow(P521, P256Order, P256Order, ProviderSignatureFailure, DisplayName = "both are below a larger group's order")]
    [DataRow(P256, "FF", "01", UnreadableSignature, DisplayName = "r is negative")]
    [DataRow(P256, "01", "FF", UnreadableSignature, DisplayName = "s is negative")]
    public void OpenSslHandBuiltHandshakeFailure_AnEcdsaSignature_IsFirstJudgedByItsRange(string curveOid, string r, string s, string expected)
    {
        AsnWriter signature = new(AsnEncodingRules.DER);
        using (signature.PushSequence())
        {
            signature.WriteInteger(Convert.FromHexString(r));
            signature.WriteInteger(Convert.FromHexString(s));
        }

        AssertWorded(expected, new TlsRefusedSignature(new TlsCertificatePublicKey(EcPublicKey, curveOid, [], []), null, signature.Encode()));
    }

    [TestMethod]
    [DataRow(RsaEncryption, "SHA256")]
    [DataRow(RsaEncryption, "SHA512")]
    [DataRow(RsassaPss, "SHA384")]
    public void OpenSslHandBuiltHandshakeFailure_AnRsaPssSignatureOfAnotherMessage_IsABadSignature(string keyOid, string hashName)
    {
        HashAlgorithmName hash = new(hashName);
        using var rsa = RSA.Create(2048);
        TlsCertificatePublicKey key = new(keyOid, null, rsa.ExportRSAPublicKey(), []);
        byte[] signature = rsa.SignData([1, 2, 3], hash, RSASignaturePadding.Pss);

        AssertWorded(BadRsaSignature, new TlsRefusedSignature(key, hash, signature));
        AssertWorded("0200006C:rsa routines::data greater than mod len", new TlsRefusedSignature(key, hash, [.. signature, 0]));
        AssertWorded("02000086:rsa routines::last octet invalid", new TlsRefusedSignature(key, hash, []));
    }

    [TestMethod]
    public void OpenSslHandBuiltHandshakeFailure_AnRsaPkcs1SignatureOfAnotherMessage_IsABadSignature()
    {
        using var rsa = RSA.Create(2048);
        TlsCertificatePublicKey key = new(RsaEncryption, null, rsa.ExportRSAPublicKey(), []);
        byte[] signature = rsa.SignData([1, 2, 3], HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        AssertWorded(BadRsaSignature, new TlsRefusedSignature(key, null, signature));
        AssertWorded("02000077:rsa routines::wrong signature length", new TlsRefusedSignature(key, null, signature[..^1]));
    }

    private static void AssertWorded(string expected, TlsRefusedSignature refused)
    {
        TlsHandshakeFailure failure = new(TlsAlertDescription.DecryptError, null) { RefusedSignature = refused };

        Assert.AreEqual("TLS connect error: error:" + expected, TlsFailureMessages.OpenSslHandBuiltHandshakeFailure(failure));
        Assert.AreEqual(Curl.Protocol.Abstractions.CurlExitCode.SslConnectError, TlsFailureMessages.OpenSslHandBuiltHandshakeExitCode(failure));
    }
}
