using System.Security.Cryptography;
using System.Text;

namespace Curl.Extension.HttpCache;

/// <summary>
/// The cache key of a request (RFC 9111 §2): its method and target URI, the URI without user
/// information or fragment, hashed with SHA-256 into 64 lowercase hexadecimal digits that are safe
/// as a file name on every platform.
/// </summary>
public static class CacheKey
{
    /// <summary>The key of a <paramref name="method"/> request for <paramref name="targetUri"/>.</summary>
    public static string For(string method, Uri targetUri) => UriPrefix(method, targetUri);

    /// <summary>
    /// The key of a <paramref name="method"/> request for <paramref name="targetUri"/> made with <paramref name="credentialMaterial"/>
    /// (RFC 9111 §3.5): <see cref="UriPrefix"/>, a hyphen and the SHA-256 of the credential material in 64 lowercase hexadecimal
    /// digits, so a response is reused only for the same credentials and no credential reaches the cache directory in a form it can
    /// be read back from. With no material, the same key as <see cref="For(string, Uri)"/>.
    /// </summary>
    public static string For(string method, Uri targetUri, string? credentialMaterial) =>
        credentialMaterial is null
            ? UriPrefix(method, targetUri)
            : UriPrefix(method, targetUri) + "-" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(credentialMaterial)));

    /// <summary>The start of every key of a <paramref name="method"/> request for <paramref name="targetUri"/>, whatever else the key adds.</summary>
    public static string UriPrefix(string method, Uri targetUri)
    {
        var target = targetUri.GetComponents(UriComponents.HttpRequestUrl, UriFormat.UriEscaped);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(method + " " + target)));
    }
}
