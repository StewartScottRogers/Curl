namespace Curl.Extension.Sigstore;

/// <summary>Decodes the base64 of signed notes and checkpoints, whose specifications (C2SP) refuse every encoding but the canonical one of RFC 4648 section 3.5.</summary>
internal static class CanonicalBase64
{
    /// <summary>Decodes <paramref name="text" />.</summary>
    /// <param name="text">The base64, with its padding.</param>
    /// <returns>The bytes, or <see langword="null" /> when it is not base64, holds white space, or its unused bits are not zero.</returns>
    public static byte[]? Decode(string text)
    {
        var bytes = new byte[text.Length];
        if (!Convert.TryFromBase64String(text, bytes, out var length))
        {
            return null;
        }

        var decoded = bytes[..length];
        return Convert.ToBase64String(decoded) == text ? decoded : null;
    }
}
