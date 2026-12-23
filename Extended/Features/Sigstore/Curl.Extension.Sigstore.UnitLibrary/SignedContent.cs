namespace Curl.Extension.Sigstore;

/// <summary>What a bundle's <c>content</c> signs, and the signature: a <see cref="MessageSignature" /> over the artifact itself, or a <see cref="DsseEnvelope" /> over a statement about it.</summary>
/// <param name="Signature">The signature's bytes, which an RFC 3161 timestamp in the bundle covers.</param>
internal abstract record SignedContent(byte[] Signature)
{
    /// <summary>Tells why the content is not about <paramref name="artifact" />. The signature is not looked at.</summary>
    /// <param name="artifact">The downloaded bytes.</param>
    /// <returns>The reason, or <see langword="null" /> when the content is about the artifact.</returns>
    public abstract string? MismatchWith(ReadOnlySpan<byte> artifact);

    /// <summary>Gives the bytes the signature is over.</summary>
    /// <param name="artifact">The downloaded bytes, which <see cref="MismatchWith" /> has accepted.</param>
    /// <returns>The bytes.</returns>
    public abstract ReadOnlySpan<byte> SignedBytesFor(ReadOnlySpan<byte> artifact);

    /// <summary>Tells whether a digest in a log entry is of the bytes the signature is over.</summary>
    /// <param name="algorithm">The hash's name.</param>
    /// <param name="digest">The digest.</param>
    /// <returns><see langword="true" /> when it is.</returns>
    public abstract bool HasSignedBytesDigest(string? algorithm, byte[] digest);

    /// <summary>Tells whether a digest in a log entry is of the payload of a DSSE envelope.</summary>
    /// <param name="algorithm">The hash's name.</param>
    /// <param name="digest">The digest.</param>
    /// <returns><see langword="true" /> when it is; <see langword="false" /> for content that is no envelope.</returns>
    public abstract bool HasPayloadDigest(string? algorithm, byte[] digest);
}
