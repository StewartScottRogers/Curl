using System.Security.Cryptography.X509Certificates;

namespace Curl.Networking;

/// <summary>
/// Chooses the client certificate curl's <c>--ssl-auto-client-cert</c> presents: the first
/// certificate in the user's personal store (<c>CurrentUser\MY</c>, the keychain on macOS)
/// that has its private key, is valid now and may authenticate a client, as ADR-0191 decides.
/// </summary>
internal static class AutomaticClientCertificate
{
    /// <summary>The store the certificate is chosen from, as Schannel's automatic credential takes it.</summary>
    internal const string StoreName = "MY";

    private const string ClientAuthenticationUsage = "1.3.6.1.5.5.7.3.2";

    private const string AnyExtendedKeyUsage = "2.5.29.37.0";

    /// <summary>Opens the user's personal store and chooses the certificate to present.</summary>
    /// <param name="certificateStore">Opens the store.</param>
    /// <param name="now">The time the certificate must be valid at.</param>
    /// <returns>
    /// The chosen certificate, which the caller owns, or <see langword="null" /> when the store
    /// cannot be opened or holds none that qualifies; every other certificate is disposed.
    /// </returns>
    public static X509Certificate2? Choose(IClientCertificateStore certificateStore, DateTimeOffset now)
    {
        var qualifying = ChooseAll(certificateStore, now);
        foreach (var certificate in qualifying.Skip(1))
        {
            certificate.Dispose();
        }

        return qualifying.FirstOrDefault();
    }

    /// <summary>
    /// Opens the user's personal store and keeps every certificate that qualifies, in store order, so
    /// the one the server's request names can be chosen later (<see cref="FirstAcceptedBy" />).
    /// </summary>
    /// <param name="certificateStore">Opens the store.</param>
    /// <param name="now">The time the certificates must be valid at.</param>
    /// <returns>
    /// The qualifying certificates, which the caller owns; none when the store cannot be opened or
    /// holds none that qualifies. Every other certificate is disposed.
    /// </returns>
    public static X509Certificate2[] ChooseAll(IClientCertificateStore certificateStore, DateTimeOffset now)
    {
        var certificates = certificateStore.OpenCertificates(ClientCertificateStoreLocation.CurrentUser, StoreName);
        if (certificates is null)
        {
            return [];
        }

        var qualifying = certificates.Where(certificate => Qualifies(certificate, now)).ToArray();
        foreach (var certificate in certificates.Where(certificate => !qualifying.Any(kept => ReferenceEquals(kept, certificate))))
        {
            certificate.Dispose();
        }

        return qualifying;
    }

    /// <summary>Picks the first certificate the server's client-certificate request would be answered by.</summary>
    /// <param name="certificates">The certificates <see cref="ChooseAll" /> kept, in store order.</param>
    /// <param name="acceptableIssuers">The distinguished names of the authorities the server named.</param>
    /// <returns>The first certificate <see cref="IsAcceptedBy" /> accepts, or <see langword="null" /> when none is.</returns>
    internal static X509Certificate2? FirstAcceptedBy(IEnumerable<X509Certificate2> certificates, string[] acceptableIssuers) =>
        certificates.FirstOrDefault(certificate => IsAcceptedBy(certificate, acceptableIssuers));

    /// <summary>Tells whether a certificate may be presented automatically.</summary>
    /// <param name="certificate">A certificate from the store.</param>
    /// <param name="now">The time it must be valid at.</param>
    /// <returns>
    /// <see langword="true" /> when it has its private key, <paramref name="now" /> lies within its
    /// validity, and it has no extended key usage extension or one naming client authentication or
    /// any usage.
    /// </returns>
    internal static bool Qualifies(X509Certificate2 certificate, DateTimeOffset now) =>
        certificate.HasPrivateKey
        && certificate.NotBefore.ToUniversalTime() <= now.UtcDateTime
        && now.UtcDateTime <= certificate.NotAfter.ToUniversalTime()
        && AllowsClientAuthentication(certificate);

    /// <summary>
    /// Tells whether the server's client-certificate request would be answered by this certificate, as
    /// Schannel's automatic credential answers it: the request names the certificate authorities the
    /// server trusts, and a certificate is offered only when its issuer, or an issuer further up its
    /// chain, is one of them. A request that names none accepts any certificate.
    /// </summary>
    /// <param name="certificate">The certificate chosen by <see cref="Choose" />.</param>
    /// <param name="acceptableIssuers">The distinguished names of the authorities the server named.</param>
    /// <returns><see langword="true" /> when the certificate may be offered for that request.</returns>
    internal static bool IsAcceptedBy(X509Certificate2 certificate, string[] acceptableIssuers) =>
        acceptableIssuers.Length == 0
        || IssuerNamesInChain(certificate).Any(issuer => acceptableIssuers.Contains(issuer.Name, StringComparer.OrdinalIgnoreCase));

    /// <summary>Picks the first certificate a CertificateRequest naming these DER-encoded authorities would be answered by.</summary>
    /// <param name="certificates">The certificates <see cref="ChooseAll" /> kept, in store order.</param>
    /// <param name="acceptableIssuerNames">The DER distinguished names the request's <c>certificate_authorities</c> lists.</param>
    /// <returns>The first certificate <see cref="IsAcceptedByEncodedNames" /> accepts, or <see langword="null" /> when none is.</returns>
    internal static X509Certificate2? FirstAcceptedByEncodedNames(IEnumerable<X509Certificate2> certificates, IReadOnlyList<byte[]> acceptableIssuerNames) =>
        certificates.FirstOrDefault(certificate => IsAcceptedByEncodedNames(certificate, acceptableIssuerNames));

    /// <summary>
    /// Tells whether a CertificateRequest naming these DER-encoded authorities would be answered by this
    /// certificate, as <see cref="IsAcceptedBy" /> tells it for names as text,
    /// comparing the encoded names byte for byte as Schannel matches its issuer list. A request that names
    /// none accepts any certificate.
    /// </summary>
    /// <param name="certificate">A certificate from the store.</param>
    /// <param name="acceptableIssuerNames">The DER distinguished names the request lists.</param>
    /// <returns><see langword="true" /> when the certificate may be offered for that request.</returns>
    internal static bool IsAcceptedByEncodedNames(X509Certificate2 certificate, IReadOnlyList<byte[]> acceptableIssuerNames) =>
        acceptableIssuerNames.Count == 0
        || IssuerNamesInChain(certificate).Any(issuer => acceptableIssuerNames.Any(name => issuer.RawData.AsSpan().SequenceEqual(name)));

    // The subjects of the chain built from the certificate, and its own issuer.
    private static X500DistinguishedName[] IssuerNamesInChain(X509Certificate2 certificate)
    {
        using var chain = new X509Chain();
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        _ = chain.Build(certificate);
        return [.. chain.ChainElements.Select(element => element.Certificate.SubjectName), certificate.IssuerName];
    }

    private static bool AllowsClientAuthentication(X509Certificate2 certificate) =>
        certificate.Extensions.OfType<X509EnhancedKeyUsageExtension>().FirstOrDefault() is not { } usages
        || usages.EnhancedKeyUsages.Cast<System.Security.Cryptography.Oid>()
            .Any(usage => usage.Value is ClientAuthenticationUsage or AnyExtendedKeyUsage);
}
