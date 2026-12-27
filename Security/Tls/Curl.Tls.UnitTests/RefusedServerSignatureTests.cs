using System.Security.Cryptography;

namespace Curl.Tls;

/// <summary>
/// A handshake that a server's wrong signature ended says which signature, of which key, so that it can be worded as OpenSSL
/// words it (BL-7431, ADR-1994).
/// </summary>
[TestClass]
public sealed class RefusedServerSignatureTests
{
    [TestMethod]
    [DataRow("ecdsa", null)]
    [DataRow("rsa", "SHA256")]
    public void Tls13Handshake_AWrongCertificateVerify_NamesTheSignature(string kind, string? pssHash)
    {
        TestServerCredential credential = Credential(kind, TlsSignatureScheme.RsaPssRsaeSha256);
        byte[] signature = credential.SignCertificateVerify([1, 2, 3]);
        using Tls13ClientHandshake client = HandshakeDriver.Client();

        TlsHandshakeFailure? failure = HandshakeDriver.Run(
            client,
            new Tls13TestServer(credential),
            replaceFlight: flight => HandshakeDriver.Replace(flight, HandshakeType.CertificateVerify, new CertificateVerify(credential.Scheme, signature).Encode())).Failure;

        AssertNames(failure, signature, pssHash);
    }

    [TestMethod]
    [DataRow("ecdsa", 0xC009, 0, null)]
    [DataRow("rsa", 0xC013, TlsSignatureScheme.RsaPkcs1Sha256, null)]
    [DataRow("rsa", 0xC013, TlsSignatureScheme.RsaPssRsaeSha384, "SHA384")]
    public void Tls12Handshake_AWrongServerKeyExchange_NamesTheSignature(string kind, int cipherSuite, int rsaScheme, string? pssHash)
    {
        TestServerCredential credential = Credential(kind, (ushort)rsaScheme);
        Tls12TestServer server = new(credential) { CipherSuite = (ushort)cipherSuite };
        byte[] signature = credential.Sign(TlsSignatureScheme.FindTls12Rule(credential.Scheme)!, [1, 2, 3]);

        TlsHandshakeFailure? failure = Tls12HandshakeDriver.Run(Tls12HandshakeDriver.Client(), server, flight =>
        {
            byte[] original = flight.First(message => (HandshakeType)message.Bytes[0] == HandshakeType.ServerKeyExchange).Bytes;
            Tls12ServerKeyExchange decoded = Tls12ServerKeyExchange.Decode(original[4..], Tls12KeyExchange.Ecdhe, true, true).Value;
            return Tls12HandshakeDriver.Replace(flight, HandshakeType.ServerKeyExchange, (decoded with { Signature = signature }).Encode());
        }).Failure;

        AssertNames(failure, signature, pssHash);
    }

    [TestMethod]
    public void Tls13Handshake_ASchemeForAnotherKindOfKey_NamesNoSignature()
    {
        using Tls13ClientHandshake client = HandshakeDriver.Client();

        TlsHandshakeFailure? failure = HandshakeDriver.Run(
            client,
            new Tls13TestServer(TestServerCredential.Ed25519()),
            replaceFlight: flight => HandshakeDriver.Replace(flight, HandshakeType.CertificateVerify, new CertificateVerify(TlsSignatureScheme.EcdsaSecp256r1Sha256, [0]).Encode())).Failure;

        Assert.IsNotNull(failure);
        Assert.IsNull(failure.RefusedSignature);
    }

    private static TestServerCredential Credential(string kind, ushort rsaScheme) =>
        kind == "rsa" ? TestServerCredential.Rsa(rsaScheme) : TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256);

    private static void AssertNames(TlsHandshakeFailure? failure, byte[] signature, string? pssHash)
    {
        Assert.IsNotNull(failure?.RefusedSignature);
        Assert.AreEqual(TlsAlertDescription.DecryptError, failure.Alert);
        CollectionAssert.AreEqual(signature, failure.RefusedSignature.Signature);
        Assert.AreEqual(pssHash, failure.RefusedSignature.PssHash?.Name);
        Assert.AreEqual(signature.Length < 80 ? "1.2.840.10045.2.1" : "1.2.840.113549.1.1.1", failure.RefusedSignature.Key.AlgorithmOid);
    }
}
