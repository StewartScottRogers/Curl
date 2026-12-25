using System.Security.Cryptography;

namespace Curl.Tls;

/// <summary>
/// A key share on a <see cref="SecPrimeCurve" />, such as secp256r1 (RFC 8446 section 4.2.8.2): the
/// public value is the uncompressed point <c>04 || X || Y</c> and the shared secret is the
/// X coordinate, both at the curve's full coordinate length.
/// </summary>
public sealed class EcdhKeyShare : Tls13KeyShare
{
    private const byte UncompressedPoint = 0x04;

    private readonly ECDiffieHellman key;
    private readonly int platformCoordinateLength;

    /// <summary>Creates the share of <paramref name="key" />, which it takes ownership of.</summary>
    /// <param name="group">The named group: secp224k1, secp224r1, secp256k1, secp256r1, secp384r1 or secp521r1.</param>
    /// <param name="key">A private key on that group's curve.</param>
    /// <exception cref="ArgumentOutOfRangeException">The group is not one of those curves.</exception>
    public EcdhKeyShare(ushort group, ECDiffieHellman key)
        : base(group, PublicKeyOf(SecPrimeCurve.Of(group), key))
    {
        this.key = key;
        platformCoordinateLength = key.ExportParameters(false).Q.X!.Length;
    }

    /// <summary>Generates a fresh key pair on <paramref name="group" />'s curve.</summary>
    /// <param name="group">The named group: secp224k1, secp224r1, secp256k1, secp256r1, secp384r1 or secp521r1.</param>
    /// <returns>The share.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The group is not one of those curves.</exception>
    public static EcdhKeyShare Generate(ushort group) => new(group, ECDiffieHellman.Create(SecPrimeCurve.Of(group).Curve));

    /// <inheritdoc />
    public override byte[]? ComputeSharedSecret(byte[] peerPublicKey)
    {
        ArgumentNullException.ThrowIfNull(peerPublicKey);
        SecPrimeCurve curve = SecPrimeCurve.Of(Group);
        int length = curve.CoordinateLength;
        if (peerPublicKey.Length != 1 + (2 * length) || peerPublicKey[0] != UncompressedPoint)
        {
            return null;
        }

        byte[] x = peerPublicKey[1..(1 + length)];
        byte[] y = peerPublicKey[(1 + length)..];
        if (!curve.Contains(x, y))
        {
            return null;
        }

        using ECDiffieHellman peerKey = ECDiffieHellman.Create(new ECParameters { Curve = curve.Curve, Q = new ECPoint { X = AsPlatformCoordinate(x), Y = AsPlatformCoordinate(y) } });
        return key.DeriveRawSecretAgreement(peerKey.PublicKey);
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        key.Dispose();
        base.Dispose(disposing);
    }

    /// <summary>
    /// Pads <paramref name="coordinate" /> on the right to the length the platform's ECDH gives one of this key. It is the
    /// curve's own but for secp224k1 on Windows, whose group order is 225 bits: CNG adds a zero byte after each coordinate.
    /// </summary>
    private byte[] AsPlatformCoordinate(byte[] coordinate)
    {
        byte[] padded = new byte[platformCoordinateLength];
        coordinate.CopyTo(padded, 0);
        return padded;
    }

    private static byte[] PublicKeyOf(SecPrimeCurve curve, ECDiffieHellman key)
    {
        ArgumentNullException.ThrowIfNull(key);
        int length = curve.CoordinateLength;
        ECParameters parameters = key.ExportParameters(false);
        byte[] publicKey = new byte[1 + (2 * length)];
        publicKey[0] = UncompressedPoint;
        parameters.Q.X.AsSpan(0, length).CopyTo(publicKey.AsSpan(1));
        parameters.Q.Y.AsSpan(0, length).CopyTo(publicKey.AsSpan(1 + length));
        return publicKey;
    }
}
