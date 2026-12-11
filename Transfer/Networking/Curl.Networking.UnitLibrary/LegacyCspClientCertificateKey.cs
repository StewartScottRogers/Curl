using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Networking;

/// <summary>
/// Tells a client certificate whose private key lives in a legacy Windows CSP (such as
/// <c>Microsoft Enhanced Cryptographic Provider v1.0</c>) from one whose key is in a CNG key storage provider.
/// curl 8.23.0's Schannel build sends no certificate for the first kind, whatever its extended key usage: Schannel
/// answers the server's CertificateRequest with an empty Certificate message (STD-447, measured with a
/// <c>CurrentUser\MY</c> certificate of each kind against <c>openssl s_server -verify 1</c>).
/// </summary>
internal static class LegacyCspClientCertificateKey
{
    // The legacy CSPs are all named "... Cryptographic Provider ..." ("Microsoft Base", "Microsoft Strong",
    // "Microsoft Enhanced", "Microsoft Enhanced RSA and AES"); a CNG provider is a "... Key Storage Provider"
    // or the "Microsoft Platform Crypto Provider".
    private const string LegacyCspProviderWord = "Cryptographic Provider";

    /// <summary>Returns whether the certificate's private key is stored by a legacy CSP.</summary>
    /// <param name="certificate">The client certificate, or <see langword="null" />.</param>
    /// <returns><see langword="true" /> when Schannel declines to use the key.</returns>
    internal static bool KeyIsHeldByLegacyCsp(X509Certificate2? certificate) =>
        certificate is not null and not HandBuiltKeyCertificate && ProviderNameOf(certificate) is { } provider && IsLegacyCspProvider(provider);

    /// <summary>Returns whether a key storage provider's name is that of a legacy CSP.</summary>
    /// <param name="provider">The provider's name.</param>
    /// <returns><see langword="true" /> for a legacy CSP.</returns>
    internal static bool IsLegacyCspProvider(string provider) =>
        provider.Contains(LegacyCspProviderWord, StringComparison.OrdinalIgnoreCase);

    // .NET on Windows opens a CAPI key through CNG and names its provider; elsewhere there is no CNG key.
    private static string? ProviderNameOf(X509Certificate2 certificate)
    {
        using var rsa = certificate.GetRSAPrivateKey();
        return rsa is RSACng cng ? cng.Key.Provider!.Provider : null;
    }
}
