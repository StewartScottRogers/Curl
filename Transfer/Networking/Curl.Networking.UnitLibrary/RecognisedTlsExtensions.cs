using System.Collections.Frozen;

using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// The TLS extensions the libraries behind curl 8.24.0 know: each ends the handshake when a server sends one of them that was not
/// asked for, and passes over any other. Measured by sending each type in EncryptedExtensions and beside the certificate (ADR-1895).
/// </summary>
internal static class RecognisedTlsExtensions
{
    // The types TlsExtensionType does not name, because Curl.Tls neither sends nor reads them.
    private const TlsExtensionType MaxFragmentLength = (TlsExtensionType)1;

    private const TlsExtensionType UseSrtp = (TlsExtensionType)14;

    private const TlsExtensionType SignedCertificateTimestamp = (TlsExtensionType)18;

    private const TlsExtensionType ClientCertificateType = (TlsExtensionType)19;

    private const TlsExtensionType ServerCertificateType = (TlsExtensionType)20;

    private const TlsExtensionType NextProtocolNegotiation = (TlsExtensionType)13172;

    private const TlsExtensionType CryptoProBugWorkaround = (TlsExtensionType)0xfde8;

    /// <summary>Gets the extensions OpenSSL 4.1.1 knows.</summary>
    internal static IReadOnlySet<TlsExtensionType> OpenSsl { get; } = new[]
    {
        TlsExtensionType.ServerName,
        MaxFragmentLength,
        TlsExtensionType.StatusRequest,
        TlsExtensionType.SupportedGroups,
        TlsExtensionType.EcPointFormats,
        TlsExtensionType.Srp,
        TlsExtensionType.SignatureAlgorithms,
        UseSrtp,
        TlsExtensionType.ApplicationLayerProtocolNegotiation,
        SignedCertificateTimestamp,
        ClientCertificateType,
        ServerCertificateType,
        TlsExtensionType.EncryptThenMac,
        TlsExtensionType.ExtendedMasterSecret,
        TlsExtensionType.CompressCertificate,
        TlsExtensionType.SessionTicket,
        TlsExtensionType.PreSharedKey,
        TlsExtensionType.EarlyData,
        TlsExtensionType.SupportedVersions,
        TlsExtensionType.Cookie,
        TlsExtensionType.PskKeyExchangeModes,
        TlsExtensionType.CertificateAuthorities,
        TlsExtensionType.PostHandshakeAuth,
        TlsExtensionType.SignatureAlgorithmsCert,
        TlsExtensionType.KeyShare,
        TlsExtensionType.QuicTransportParameters,
        NextProtocolNegotiation,
        TlsExtensionType.EchOuterExtensions,
        CryptoProBugWorkaround,
        TlsExtensionType.EncryptedClientHello,
        TlsExtensionType.RenegotiationInfo,
    }.ToFrozenSet();

    /// <summary>Gets the extensions LibreSSL 4.4.1 knows.</summary>
    internal static IReadOnlySet<TlsExtensionType> LibreSsl { get; } = new[]
    {
        TlsExtensionType.ServerName,
        TlsExtensionType.StatusRequest,
        TlsExtensionType.SupportedGroups,
        TlsExtensionType.EcPointFormats,
        TlsExtensionType.SignatureAlgorithms,
        UseSrtp,
        TlsExtensionType.ApplicationLayerProtocolNegotiation,
        TlsExtensionType.SessionTicket,
        TlsExtensionType.PreSharedKey,
        TlsExtensionType.SupportedVersions,
        TlsExtensionType.Cookie,
        TlsExtensionType.PskKeyExchangeModes,
        TlsExtensionType.KeyShare,
        TlsExtensionType.QuicTransportParameters,
        TlsExtensionType.RenegotiationInfo,
    }.ToFrozenSet();
}
