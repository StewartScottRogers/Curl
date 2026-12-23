using System.Collections.Frozen;
using System.Formats.Asn1;
using System.Numerics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Networking;

/// <summary>
/// The connect error curl 8.24.0's OpenSSL build gives for a chain holding a signature its issuer's key does not verify:
/// OpenSSL 4.1.1 leaves its provider's error in the queue, so curl exits 35 with that error rather than 60 with the
/// verify result (measured on Linux against <c>openssl s_server</c>, BL-7223, ADR-1817).
/// </summary>
internal static class OpenSslSignatureFailure
{
    private const string Prefix = "TLS connect error: error:";

    private const string ProviderSignatureFailure = Prefix + "030000EA:digital envelope routines::provider signature failure";
    private const string WrongSignatureLength = Prefix + "02000077:rsa routines::wrong signature length";
    private const string DataTooLargeForModulus = Prefix + "02000084:rsa routines::data too large for modulus";
    private const string InvalidPadding = Prefix + "0200008A:rsa routines::invalid padding";
    private const string BadSignature = Prefix + "02000068:rsa routines::bad signature";
    private const string FirstOctetInvalid = Prefix + "02000085:rsa routines::first octet invalid";
    private const string LastOctetInvalid = Prefix + "02000086:rsa routines::last octet invalid";

    private const string RsassaPssOid = "1.2.840.113549.1.1.10";

    private static readonly FrozenSet<string> Messages = new[]
    {
        ProviderSignatureFailure, WrongSignatureLength, DataTooLargeForModulus, InvalidPadding, BadSignature, FirstOctetInvalid, LastOctetInvalid,
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Whether <paramref name="message" /> is one of these connect errors.</summary>
    /// <param name="message">A refusal's message.</param>
    /// <returns><see langword="true" /> for a signature failure's connect error.</returns>
    internal static bool Is(string message) => Messages.Contains(message);

    /// <summary>Gives the connect error for the failing signature nearest the root of <paramref name="chain" />, which OpenSSL checks first.</summary>
    /// <param name="chain">The chain built for the server certificate.</param>
    /// <returns>The message; the provider's error when no certificate with its issuer in the chain is marked as wrongly signed.</returns>
    internal static string MessageOf(X509Chain chain) =>
        MessageOf([.. chain.ChainElements.Select(element => (element.Certificate, element.ChainElementStatus.Any(status => status.Status == X509ChainStatusFlags.NotSignatureValid)))]);

    /// <summary>Gives the connect error for the failing signature nearest the root, as <see cref="MessageOf(X509Chain)" /> does.</summary>
    /// <param name="chain">Each certificate of the chain, the server's first, and whether its signature is marked wrong.</param>
    /// <returns>The message.</returns>
    internal static string MessageOf(IReadOnlyList<(X509Certificate2 Certificate, bool IsWronglySigned)> chain)
    {
        for (var index = chain.Count - 2; index >= 0; index--)
        {
            if (chain[index].IsWronglySigned)
            {
                return MessageOf(chain[index].Certificate, chain[index + 1].Certificate);
            }
        }

        return ProviderSignatureFailure;
    }

    /// <summary>Gives the connect error for <paramref name="certificate" />, whose signature <paramref name="issuer" />'s key does not verify.</summary>
    /// <param name="certificate">The wrongly signed certificate.</param>
    /// <param name="issuer">The certificate the chain takes to have signed it.</param>
    /// <returns>OpenSSL's first queued error for an issuer's RSA key; its provider's one error for any other key.</returns>
    internal static string MessageOf(X509Certificate2 certificate, X509Certificate2 issuer)
    {
        using var rsa = issuer.GetRSAPublicKey();
        if (rsa is null)
        {
            return ProviderSignatureFailure;
        }

        var (algorithm, signature) = ReadSignature(certificate.RawData);
        return RsaMessageOf(rsa.ExportParameters(false), algorithm, signature);
    }

    // OpenSSL's order: the signature's length, then its value against the modulus, then what it decrypts to.
    private static string RsaMessageOf(RSAParameters key, string algorithm, byte[] signature)
    {
        if (signature.Length != key.Modulus!.Length)
        {
            return WrongSignatureLength;
        }

        var modulus = new BigInteger(key.Modulus, isUnsigned: true, isBigEndian: true);
        var value = new BigInteger(signature, isUnsigned: true, isBigEndian: true);
        if (value >= modulus)
        {
            return DataTooLargeForModulus;
        }

        var exponent = new BigInteger(key.Exponent, isUnsigned: true, isBigEndian: true);
        var decrypted = BigInteger.ModPow(value, exponent, modulus).ToByteArray(isUnsigned: true, isBigEndian: true);
        var encoded = new byte[signature.Length];
        decrypted.CopyTo(encoded, encoded.Length - decrypted.Length);
        return algorithm == RsassaPssOid ? PssMessageOf(encoded, (int)modulus.GetBitLength()) : Pkcs1MessageOf(encoded);
    }

    // PKCS #1 v1.5 block type 1 starts 00 01; with it, the padding reads and only the digest differs.
    private static string Pkcs1MessageOf(byte[] encoded) => encoded[0] == 0 && encoded[1] == 1 ? BadSignature : InvalidPadding;

    // EMSA-PSS: the bits above the modulus length less one must be clear, then the block ends in BC.
    private static string PssMessageOf(byte[] encoded, int modulusBits)
    {
        if (encoded[0] >> ((modulusBits - 1) & 7) != 0)
        {
            return FirstOctetInvalid;
        }

        return encoded[^1] == 0xBC ? BadSignature : LastOctetInvalid;
    }

    // Certificate ::= SEQUENCE { tbsCertificate, signatureAlgorithm, signatureValue } (RFC 5280 section 4.1).
    private static (string Algorithm, byte[] Signature) ReadSignature(byte[] certificate)
    {
        var sequence = new AsnReader(certificate, AsnEncodingRules.DER).ReadSequence();
        sequence.ReadEncodedValue();
        var algorithm = sequence.ReadSequence().ReadObjectIdentifier();
        return (algorithm, sequence.ReadBitString(out _));
    }
}
