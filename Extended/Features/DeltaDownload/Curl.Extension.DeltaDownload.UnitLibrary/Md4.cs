namespace Curl.Extension.DeltaDownload;

/// <summary>
/// The MD4 message digest (RFC 1320) zsync 0.6's block checksums are the leading bytes of. The digest itself is
/// the shared <see cref="Curl.Cryptography.Md4" /> (BL-6755), which an extension may reference; this gives it as an array.
/// </summary>
internal static class Md4
{
    /// <summary>Gives the 16-byte MD4 digest of <paramref name="data" /> (RFC 1320 section 3).</summary>
    public static byte[] Hash(ReadOnlySpan<byte> data)
    {
        byte[] digest = new byte[Curl.Cryptography.Md4.HashSize];
        Curl.Cryptography.Md4.HashData(data, digest);
        return digest;
    }
}
