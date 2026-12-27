using System.Collections.Frozen;
using System.Formats.Asn1;
using System.Numerics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Cryptography;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// The connect error curl 8.24.0's OpenSSL build gives for a chain holding a signature its issuer's key does not verify:
/// OpenSSL 4.1.1 leaves its provider's error in the queue, so curl exits 35 with that error rather than 60 with the
/// verify result (measured on Linux against <c>openssl s_server</c>, BL-7223, ADR-1817). An RSA key's error follows what the
/// signature decrypts to, so another key gives any of them by chance (BL-7244). A server's wrong signature on a handshake
/// message ends with the same errors (BL-7431, ADR-1994).
/// </summary>
internal static class OpenSslSignatureFailure
{
    private const string Prefix = "TLS connect error: error:";

    private const string ProviderSignatureFailure = Prefix + "030000EA:digital envelope routines::provider signature failure";
    private const string UnreadableSignature = Prefix + "0A00007B:SSL routines::bad signature";
    private const string EllipticCurveBadSignature = Prefix + "0800009C:elliptic curve routines::bad signature";
    private const string DataGreaterThanModulusLength = Prefix + "0200006C:rsa routines::data greater than mod len";
    private const string WrongSignatureLength = Prefix + "02000077:rsa routines::wrong signature length";
    private const string DataTooLargeForModulus = Prefix + "02000084:rsa routines::data too large for modulus";
    private const string InvalidPadding = Prefix + "0200008A:rsa routines::invalid padding";
    private const string BadSignature = Prefix + "02000068:rsa routines::bad signature";
    private const string FirstOctetInvalid = Prefix + "02000085:rsa routines::first octet invalid";
    private const string LastOctetInvalid = Prefix + "02000086:rsa routines::last octet invalid";
    private const string SaltLengthRecoveryFailed = Prefix + "02000087:rsa routines::salt length recovery failed";
    private const string SaltLengthCheckFailed = Prefix + "02000088:rsa routines::salt length check failed";
    private const string BlockTypeIsNot01 = Prefix + "0200006A:rsa routines::block type is not 01";
    private const string BadFixedHeaderDecrypt = Prefix + "02000066:rsa routines::bad fixed header decrypt";
    private const string NullBeforeBlockMissing = Prefix + "02000071:rsa routines::null before block missing";
    private const string BadPadByteCount = Prefix + "02000067:rsa routines::bad pad byte count";

    private const string RsassaPssOid = "1.2.840.113549.1.1.10";
    private const string RsaEncryptionOid = "1.2.840.113549.1.1.1";
    private const string EcPublicKeyOid = "1.2.840.10045.2.1";
    private const string DsaOid = "1.2.840.10040.4.1";

    private static readonly FrozenSet<string> Messages = new[]
    {
        ProviderSignatureFailure, DataGreaterThanModulusLength, WrongSignatureLength, DataTooLargeForModulus, InvalidPadding, BadSignature, FirstOctetInvalid, LastOctetInvalid,
        SaltLengthRecoveryFailed, SaltLengthCheckFailed, BlockTypeIsNot01, BadFixedHeaderDecrypt, NullBeforeBlockMissing, BadPadByteCount,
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

        var (algorithm, parameters, signature) = ReadSignature(certificate.RawData);
        var isPss = algorithm == RsassaPssOid;
        return RsaMessageOf(rsa.ExportParameters(false), isPss, isPss ? RsaPssSignatureParameters.Read(parameters) : null, signature);
    }

    /// <summary>
    /// Gives the connect error for a server's signature on a handshake message, a CertificateVerify or a ServerKeyExchange, that
    /// its certificate's key does not verify (measured with curl 8.24.0 on OpenSSL 3.5.10, BL-7431, ADR-1994).
    /// </summary>
    /// <param name="refused">The signature and the key.</param>
    /// <returns>The message.</returns>
    internal static string MessageOf(TlsRefusedSignature refused) => refused.Key.AlgorithmOid switch
    {
        RsaEncryptionOid or RsassaPssOid => RsaMessageOf(refused),
        EcPublicKeyOid or DsaOid => refused.Signature.Length == 0 ? ProviderSignatureFailure : PairMessageOf(refused),
        _ => ProviderSignatureFailure,
    };

    private static string RsaMessageOf(TlsRefusedSignature refused)
    {
        // A TLS scheme's salt is as long as its hash, and its mask is made with that hash.
        var parameters = refused.PssHash is { } hash ? new RsaPssSignatureParameters(hash, hash, CryptographicOperations.HashData(hash, ReadOnlySpan<byte>.Empty).Length) : null;
        using var rsa = RSA.Create();
        try
        {
            rsa.ImportRSAPublicKey(refused.Key.KeyBits, out _);
        }
        catch (CryptographicException)
        {
            // A TLS 1.0 signature is checked without the platform, which may refuse the server's key here.
            return ProviderSignatureFailure;
        }

        return RsaMessageOf(rsa.ExportParameters(false), parameters is not null, parameters, refused.Signature);
    }

    // OpenSSL's provider queues no error for a pair it cannot read, and its elliptic curves one for an r or s outside the group.
    private static string PairMessageOf(TlsRefusedSignature refused)
    {
        if (ReadPair(refused.Signature) is not { } pair)
        {
            return UnreadableSignature;
        }

        if (refused.Key.AlgorithmOid == DsaOid)
        {
            return ProviderSignatureFailure;
        }

        var order = Pkcs12EcKeyCurve.OrderOf(refused.Key.CurveOid);
        return IsInGroup(pair.R, order) && IsInGroup(pair.S, order) ? ProviderSignatureFailure : EllipticCurveBadSignature;
    }

    private static bool IsInGroup(BigInteger value, BigInteger? order) => value.Sign > 0 && !(value >= order);

    // The DER of an ECDSA or DSA signature is a SEQUENCE of r and s, neither negative.
    private static (BigInteger R, BigInteger S)? ReadPair(byte[] signature)
    {
        try
        {
            var reader = new AsnReader(signature, AsnEncodingRules.DER);
            var values = reader.ReadSequence();
            var (r, s) = (values.ReadInteger(), values.ReadInteger());
            return values.HasData || reader.HasData || r.Sign < 0 || s.Sign < 0 ? null : (r, s);
        }
        catch (AsnContentException)
        {
            return null;
        }
    }

    /// <summary>Gives the connect error for a signature an RSA key does not verify, checking in OpenSSL's order.</summary>
    /// <param name="key">The issuer's public key.</param>
    /// <param name="isPss">Whether the signature is RSASSA-PSS, else PKCS #1 v1.5.</param>
    /// <param name="parameters">What the RSASSA-PSS signature states; <see langword="null" /> when that cannot be read.</param>
    /// <param name="signature">The signature.</param>
    /// <returns>The error for its length, else for its value against the modulus, else for the block it decrypts to.</returns>
    internal static string RsaMessageOf(RSAParameters key, bool isPss, RsaPssSignatureParameters? parameters, byte[] signature)
    {
        if (LengthMessageOf(signature.Length, key.Modulus!.Length, isPss) is { } wrongLength)
        {
            return wrongLength;
        }

        var modulus = new BigInteger(key.Modulus, isUnsigned: true, isBigEndian: true);
        var value = new BigInteger(signature, isUnsigned: true, isBigEndian: true);
        if (value >= modulus)
        {
            return DataTooLargeForModulus;
        }

        var exponent = new BigInteger(key.Exponent, isUnsigned: true, isBigEndian: true);
        var decrypted = BigInteger.ModPow(value, exponent, modulus).ToByteArray(isUnsigned: true, isBigEndian: true);
        var encoded = new byte[key.Modulus.Length];
        decrypted.CopyTo(encoded, encoded.Length - decrypted.Length);
        return isPss ? PssMessageOf(encoded, (int)modulus.GetBitLength(), parameters) : Pkcs1MessageOf(encoded);
    }

    // PKCS #1 v1.5 needs the modulus's length. PSS is decrypted whatever it is, unless longer (measured, ADR-1994).
    private static string? LengthMessageOf(int signatureLength, int modulusLength, bool isPss)
    {
        if (isPss)
        {
            return signatureLength > modulusLength ? DataGreaterThanModulusLength : null;
        }

        return signatureLength == modulusLength ? null : WrongSignatureLength;
    }

    // PKCS #1 v1.5 block type 1: 00 01, at least eight FF, 00, then the digest.
    private static string Pkcs1MessageOf(byte[] encoded)
    {
        if (encoded[0] != 0)
        {
            return InvalidPadding;
        }

        return encoded[1] == 1 ? Pkcs1FillMessageOf(encoded.AsSpan(2)) : BlockTypeIsNot01;
    }

    private static string Pkcs1FillMessageOf(ReadOnlySpan<byte> afterBlockType)
    {
        var fillLength = afterBlockType.IndexOfAnyExcept((byte)0xFF);
        if (fillLength < 0)
        {
            return NullBeforeBlockMissing;
        }

        if (afterBlockType[fillLength] != 0)
        {
            return BadFixedHeaderDecrypt;
        }

        return fillLength < 8 ? BadPadByteCount : BadSignature;
    }

    // EMSA-PSS: the bits above the modulus length less one must be clear, then the block ends in BC.
    private static string PssMessageOf(byte[] encoded, int modulusBits, RsaPssSignatureParameters? parameters)
    {
        var bitsUsedInFirstOctet = (modulusBits - 1) & 7;
        if (encoded[0] >> bitsUsedInFirstOctet != 0)
        {
            return FirstOctetInvalid;
        }

        if (encoded[^1] != 0xBC)
        {
            return LastOctetInvalid;
        }

        // With no bit used, the first octet is not part of the encoding.
        return parameters is null ? BadSignature
            : bitsUsedInFirstOctet == 0 ? PssSaltMessageOf(encoded.AsSpan(1), 0xFF, parameters)
            : PssSaltMessageOf(encoded, (byte)((1 << bitsUsedInFirstOctet) - 1), parameters);
    }

    // The encoding is maskedDB || H || BC, and DB is zeros || 01 || salt.
    private static string PssSaltMessageOf(ReadOnlySpan<byte> encoding, byte firstOctetMask, RsaPssSignatureParameters parameters)
    {
        var hashLength = CryptographicOperations.HashData(parameters.Hash, ReadOnlySpan<byte>.Empty).Length;
        var blockLength = encoding.Length - hashLength - 1;
        if (blockLength <= 0)
        {
            // A key too small for the hash, which curl's security level refuses before the signature is checked.
            return BadSignature;
        }

        var block = encoding[..blockLength].ToArray();
        RsaPssVerification.ApplyMgf1Mask(block, encoding.Slice(blockLength, hashLength), parameters.MaskHash);
        block[0] &= firstOctetMask;
        var markerIndex = block.AsSpan().IndexOfAnyExcept((byte)0);
        if (markerIndex < 0 || block[markerIndex] != 1)
        {
            return SaltLengthRecoveryFailed;
        }

        return blockLength - markerIndex - 1 == parameters.SaltLength ? BadSignature : SaltLengthCheckFailed;
    }

    // Certificate ::= SEQUENCE { tbsCertificate, signatureAlgorithm, signatureValue } (RFC 5280 section 4.1).
    private static (string Algorithm, ReadOnlyMemory<byte> Parameters, byte[] Signature) ReadSignature(byte[] certificate)
    {
        var sequence = new AsnReader(certificate, AsnEncodingRules.DER).ReadSequence();
        sequence.ReadEncodedValue();
        var identifier = sequence.ReadSequence();
        var algorithm = identifier.ReadObjectIdentifier();
        var parameters = identifier.HasData ? identifier.ReadEncodedValue() : ReadOnlyMemory<byte>.Empty;
        return (algorithm, parameters, sequence.ReadBitString(out _));
    }
}
