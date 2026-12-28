using System.Formats.Asn1;
using System.Numerics;

namespace Curl.Networking;

/// <summary>
/// Recomputes the wrong parts of a PKCS#12 file's RSA private key from the right ones. OpenSSL signs with the primes and CRT parts,
/// falls back to the private exponent when the result does not verify, and so uses such a key (curl 8.24.0 gives exit 0); the base
/// class library refuses it (BL-7378).
/// </summary>
internal static class Pkcs12RsaKeyParts
{
    private const string RsaOid = "1.2.840.113549.1.1.1";

    /// <summary>
    /// The <c>PrivateKeyInfo</c> with its parts made to agree, when it is an RSA key with a wrong one that the primes give; else the
    /// bytes unchanged. <c>SignsWrongly</c> says that neither the private exponent nor the CRT parts were right: curl's OpenSSL
    /// build then sends a signature the server refuses, so the key repaired here must not sign rightly either.
    /// </summary>
    public static (byte[] PrivateKeyInfo, bool SignsWrongly) MadeConsistent(byte[] privateKeyInfo)
    {
        try
        {
            return ReadRsaKey(privateKeyInfo) is { } key && WithBothPrimes(key) is { } primes && Repaired(key, primes) is { } repaired
                ? (Encode(repaired), !HasRightCrtParts(primes) && !HasRightPrivateExponent(primes))
                : (privateKeyInfo, false);
        }
        catch (AsnContentException)
        {
            return (privateKeyInfo, false);
        }
    }

    // PrivateKeyInfo ::= SEQUENCE { version, AlgorithmIdentifier, privateKey OCTET STRING, ... }, the octets of an RSA key being
    // RSAPrivateKey ::= SEQUENCE { version, n, e, d, p, q, dP, dQ, qInv } (RFC 8017 appendix A.1.2).
    private static RsaKey? ReadRsaKey(byte[] privateKeyInfo)
    {
        var info = new AsnReader(privateKeyInfo, AsnEncodingRules.BER).ReadSequence();
        info.ReadInteger();
        if (info.ReadSequence().ReadObjectIdentifier() != RsaOid)
        {
            return null;
        }

        var key = new AsnReader(info.ReadOctetString(), AsnEncodingRules.BER).ReadSequence();
        key.ReadInteger();
        return new(key.ReadInteger(), key.ReadInteger(), key.ReadInteger(), key.ReadInteger(), key.ReadInteger(), key.ReadInteger(), key.ReadInteger(), key.ReadInteger());
    }

    // Null when the parts already agree.
    private static RsaKey? Repaired(RsaKey key, RsaKey primes)
    {
        var p = primes.P - 1;
        var q = primes.Q - 1;
        var d = InverseOf(primes.E, p * q / BigInteger.GreatestCommonDivisor(p, q));
        var repaired = primes with { D = d, Dp = d % p, Dq = d % q, QInv = BigInteger.ModPow(primes.Q, primes.P - 2, primes.P) };
        return IsSame(key, repaired) ? null : repaired;
    }

    // A key already whole keeps its own private exponent, which may be another of the exponents that work.
    private static bool IsSame(RsaKey key, RsaKey repaired) =>
        key.P == repaired.P && key.Q == repaired.Q && HasRightCrtParts(key) && HasRightPrivateExponent(key);

    private static RsaKey? WithBothPrimes(RsaKey key) =>
        BigInteger.Min(key.P, key.Q) <= 2 ? null
        : key.P * key.Q == key.N ? key
        : key.N % key.P == 0 ? key with { Q = key.N / key.P }
        : key.N % key.Q == 0 ? key with { P = key.N / key.Q }
        : null;

    private static bool HasRightCrtParts(RsaKey key) =>
        (key.E * key.Dp % (key.P - 1)).IsOne && (key.E * key.Dq % (key.Q - 1)).IsOne && (key.QInv * key.Q % key.P).IsOne;

    private static bool HasRightPrivateExponent(RsaKey key) =>
        (key.E * key.D % (key.P - 1)).IsOne && (key.E * key.D % (key.Q - 1)).IsOne;

    // The extended Euclidean algorithm. A value with no inverse gives a number that fails the check the key's loader makes.
    private static BigInteger InverseOf(BigInteger value, BigInteger modulus)
    {
        var (remainder, nextRemainder) = (modulus, value % modulus);
        var (factor, nextFactor) = (BigInteger.Zero, BigInteger.One);
        while (!nextRemainder.IsZero)
        {
            var quotient = remainder / nextRemainder;
            (remainder, nextRemainder) = (nextRemainder, remainder - (quotient * nextRemainder));
            (factor, nextFactor) = (nextFactor, factor - (quotient * nextFactor));
        }

        return factor.Sign < 0 ? factor + modulus : factor;
    }

    private static byte[] Encode(RsaKey key)
    {
        AsnWriter parts = new(AsnEncodingRules.DER);
        using (parts.PushSequence())
        {
            foreach (var part in (BigInteger[])[0, key.N, key.E, key.D, key.P, key.Q, key.Dp, key.Dq, key.QInv])
            {
                parts.WriteInteger(part);
            }
        }

        AsnWriter info = new(AsnEncodingRules.DER);
        using (info.PushSequence())
        {
            info.WriteInteger(0);
            using (info.PushSequence())
            {
                info.WriteObjectIdentifier(RsaOid);
                info.WriteNull();
            }

            info.WriteOctetString(parts.Encode());
        }

        return info.Encode();
    }

    private sealed record RsaKey(BigInteger N, BigInteger E, BigInteger D, BigInteger P, BigInteger Q, BigInteger Dp, BigInteger Dq, BigInteger QInv);
}
