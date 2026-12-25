namespace Curl.Extension.PrivacyPass.Wire;

/// <summary>The base64url encoding of RFC 4648 §5 that RFC 9577 §2.1.1 and §2.2.1 put its parameters in.</summary>
internal static class Base64Url
{
    /// <summary>Encodes <paramref name="bytes"/> without padding.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The base64url text.</returns>
    public static string Encode(byte[] bytes) => System.Buffers.Text.Base64Url.EncodeToString(bytes);

    /// <summary>Decodes <paramref name="text"/>, with or without padding.</summary>
    /// <param name="text">The base64url text.</param>
    /// <returns>The bytes, or <see langword="null"/> when the text is not base64url.</returns>
    public static byte[]? Decode(string text)
    {
        var unpadded = text.AsSpan().TrimEnd('=');
        var bytes = new byte[System.Buffers.Text.Base64Url.GetMaxDecodedLength(unpadded.Length)];
        var status = System.Buffers.Text.Base64Url.DecodeFromChars(unpadded, bytes, out _, out var written);
        return status == System.Buffers.OperationStatus.Done ? bytes[..written] : null;
    }
}
