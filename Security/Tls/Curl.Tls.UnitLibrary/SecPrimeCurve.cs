using System.Numerics;
using System.Security.Cryptography;

namespace Curl.Tls;

/// <summary>
/// The prime curves of SEC 2 a key share can be made on: the NIST curves P-224, P-256, P-384 and P-521,
/// where a is -3, and secp224k1 and secp256k1, where a is 0. Each has the constants
/// that check a peer's public point lies on the curve (RFC 8446 section 4.2.8.2). The
/// check runs on public values only, so it needs no constant-time arithmetic, and it
/// refuses a bad point the same way on every platform before the BCL sees it.
/// </summary>
internal sealed class SecPrimeCurve
{
    private static readonly SecPrimeCurve P224K1 = new(
        ECCurve.CreateFromValue("1.3.132.0.32"),
        28,
        0,
        "fffffffffffffffffffffffffffffffffffffffffffffffeffffe56d",
        "05");

    private static readonly SecPrimeCurve P224 = new(
        ECCurve.CreateFromValue("1.3.132.0.33"),
        28,
        -3,
        "ffffffffffffffffffffffffffffffff000000000000000000000001",
        "b4050a850c04b3abf54132565044b0b7d7bfd8ba270b39432355ffb4");

    private static readonly SecPrimeCurve P256K1 = new(
        ECCurve.CreateFromValue("1.3.132.0.10"),
        32,
        0,
        "fffffffffffffffffffffffffffffffffffffffffffffffffffffffefffffc2f",
        "07");

    private static readonly SecPrimeCurve P256 = new(
        ECCurve.NamedCurves.nistP256,
        32,
        -3,
        "ffffffff00000001000000000000000000000000ffffffffffffffffffffffff",
        "5ac635d8aa3a93e7b3ebbd55769886bc651d06b0cc53b0f63bce3c3e27d2604b");

    private static readonly SecPrimeCurve P384 = new(
        ECCurve.NamedCurves.nistP384,
        48,
        -3,
        "fffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffeffffffff0000000000000000ffffffff",
        "b3312fa7e23ee7e4988e056be3f82d19181d9c6efe8141120314088f5013875ac656398d8a2ed19d2a85c8edd3ec2aef");

    private static readonly SecPrimeCurve P521 = new(
        ECCurve.NamedCurves.nistP521,
        66,
        -3,
        "01ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff",
        "0051953eb9618e1c9a1f929a21a0b68540eea2da725b99b315f3b8b489918ef109e156193951ec7e937b1652c0bd3bb1bf073573df883d2c34f1ef451fd46b503f00");

    private readonly int a;
    private readonly BigInteger prime;
    private readonly BigInteger b;

    private SecPrimeCurve(ECCurve curve, int coordinateLength, int a, string primeHex, string bHex)
    {
        Curve = curve;
        CoordinateLength = coordinateLength;
        this.a = a;
        prime = new BigInteger(Convert.FromHexString(primeHex), isUnsigned: true, isBigEndian: true);
        b = new BigInteger(Convert.FromHexString(bHex), isUnsigned: true, isBigEndian: true);
    }

    /// <summary>Gets the BCL's named curve.</summary>
    public ECCurve Curve { get; }

    /// <summary>Gets the length in bytes of one coordinate.</summary>
    public int CoordinateLength { get; }

    /// <summary>Returns the curve of <paramref name="group" />.</summary>
    /// <param name="group">secp224k1, secp224r1, secp256k1, secp256r1, secp384r1 or secp521r1.</param>
    /// <returns>The curve.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The group is not one of these curves.</exception>
    public static SecPrimeCurve Of(ushort group) => group switch
    {
        TlsNamedGroup.Secp224k1 => P224K1,
        TlsNamedGroup.Secp224r1 => P224,
        TlsNamedGroup.Secp256k1 => P256K1,
        TlsNamedGroup.Secp256r1 => P256,
        TlsNamedGroup.Secp384r1 => P384,
        TlsNamedGroup.Secp521r1 => P521,
        _ => throw new ArgumentOutOfRangeException(nameof(group), group, "The group is not a SEC 2 prime curve a key share can be made on."),
    };

    /// <summary>Returns whether (<paramref name="x" />, <paramref name="y" />) is a point on the curve: both below the prime, and y² = x³ + ax + b.</summary>
    /// <param name="x">The X coordinate, big-endian.</param>
    /// <param name="y">The Y coordinate, big-endian.</param>
    /// <returns><see langword="true" /> when the point is on the curve.</returns>
    public bool Contains(ReadOnlySpan<byte> x, ReadOnlySpan<byte> y)
    {
        BigInteger px = new(x, isUnsigned: true, isBigEndian: true);
        BigInteger py = new(y, isUnsigned: true, isBigEndian: true);
        if (px >= prime || py >= prime)
        {
            return false;
        }

        // x³ + ax is at least -2 for x ≥ 0 and b is above 2, so the remainder is never negative.
        return BigInteger.Remainder(py * py, prime) == BigInteger.Remainder((px * px * px) + (a * px) + b, prime);
    }
}
