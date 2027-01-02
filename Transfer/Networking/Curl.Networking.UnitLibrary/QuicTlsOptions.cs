using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;
using Curl.Quic;

namespace Curl.Networking;

/// <summary>
/// Reads the TLS options for a QUIC handshake as both curl builds do, whose QUIC runs on the OpenSSL API (ADR-0290): for
/// <see cref="QuicDialer" />, and as <see cref="OwnHandshakeTerms" /> for a handler that runs its own handshake, such as
/// <c>webtransport://</c> (ADR-2057).
/// </summary>
internal static class QuicTlsOptions
{
    /// <summary>The refusal when the version range leaves out TLS 1.3.</summary>
    internal const string VersionRuledOut = "QUIC needs TLS 1.3, which the TLS version ceiling excludes.";

    /// <summary>
    /// Tells whether the version ceiling leaves QUIC nothing to offer: it carries TLS 1.3 only, so curl 8.23.0's <c>--http3-only</c>
    /// ends in exit 35 under a lower one (BL-6572, STD-385).
    /// </summary>
    /// <param name="options">The options.</param>
    /// <returns><see langword="true" /> when the ceiling is below TLS 1.3.</returns>
    internal static bool ExcludesTls13(TlsClientOptions options) => options.MaximumVersion is TlsVersion.Tls10 or TlsVersion.Tls11 or TlsVersion.Tls12;

    /// <summary>Gives the security level certificates are judged at; the system's <c>openssl.cnf</c> sets one for every context, a QUIC one too (ADR-1879).</summary>
    /// <param name="options">The options.</param>
    /// <param name="matchesSchannelBuild">Whether the Windows build is matched, whose QUIC runs on LibreSSL and has no level.</param>
    /// <returns>The level, 0 for none.</returns>
    internal static int SecurityLevel(TlsClientOptions options, bool matchesSchannelBuild) => matchesSchannelBuild ? 0 : OpenSslSecurityLevel.OfSystem(options);

    /// <summary>
    /// Gives the cipher suites to offer: <c>--ciphers</c> and <c>--tls13-ciphers</c> as the OpenSSL build reads them (ADR-0011), cut
    /// to the TLS 1.3 suites QUIC protects packets with, or OpenSSL's default ones without either.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <returns>The suites, or the message of the exit 59 a refused list, or one that leaves none, ends with.</returns>
    internal static (IReadOnlyList<ushort> Suites, string? FailureMessage) SelectCipherSuites(TlsClientOptions options)
    {
        var (suites, failureMessage) = OpenSslCipherSuites.Select(options.Ciphers, options.Tls13Ciphers, options.SystemPolicy);
        if (failureMessage is not null)
        {
            return ([], failureMessage);
        }

        ushort[] offered = [.. (suites ?? OpenSslCipherSuites.DefaultTls13Suites).Select(suite => (ushort)suite).Where(QuicPacketProtection.CanProtect)];
        return (offered, offered.Length == 0 ? OpenSslCipherSuites.Unapplied(options.Ciphers, options.Tls13Ciphers) : null);
    }

    /// <summary>Loads the <c>--cert</c> certificate with its key.</summary>
    /// <param name="options">The options.</param>
    /// <param name="matchesSchannelBuild">Whether the Windows build is matched, whose QUIC runs on LibreSSL.</param>
    /// <returns>The certificate, <see langword="null" /> without the option, or the failure, exit 58.</returns>
    internal static (X509Certificate2? Certificate, ConnectResult? Failure) LoadClientCertificate(TlsClientOptions options, bool matchesSchannelBuild) =>
        ClientCertificateLoader.LoadAsOpenSslBuild(
            options,
            SecurityLevel(options, matchesSchannelBuild),
            matchesSchannelBuild ? ClientCertificateLibrary.LibreSsl : ClientCertificateLibrary.OpenSsl);

    /// <summary>Gives the terms of a QUIC handshake a handler runs itself.</summary>
    /// <param name="options">The options as given, not narrowed by Windows' settings for Schannel, which LibreSSL does not read.</param>
    /// <param name="matchesSchannelBuild">Whether the Windows build is matched.</param>
    /// <returns>The terms, or the refusal: exit 35 for the version, 59 for the cipher suites, 58 for the certificate.</returns>
    internal static OwnHandshakeTerms TermsOfOwnHandshake(TlsClientOptions options, bool matchesSchannelBuild)
    {
        if (ExcludesTls13(options))
        {
            return OwnHandshakeTerms.Refused(CurlExitCode.SslConnectError, VersionRuledOut);
        }

        var (suites, suiteFailure) = SelectCipherSuites(options);
        if (suiteFailure is not null)
        {
            return OwnHandshakeTerms.Refused(CurlExitCode.SslCipher, suiteFailure);
        }

        var (certificate, certificateFailure) = LoadClientCertificate(options, matchesSchannelBuild);
        return certificateFailure is not null
            ? OwnHandshakeTerms.Refused(certificateFailure.ExitCode, certificateFailure.ErrorMessage!)
            : With(suites, certificate);
    }

    /// <summary>Gives the terms once the cipher suites and the client certificate are known.</summary>
    /// <param name="suites">The suites to offer.</param>
    /// <param name="certificate">The loaded certificate, disposed with the terms; <see langword="null" /> when none was given.</param>
    /// <returns>The terms, or exit 58 when a certificate was given and its key cannot sign.</returns>
    internal static OwnHandshakeTerms With(IReadOnlyList<ushort> suites, X509Certificate2? certificate)
    {
        if (certificate is null)
        {
            return OwnHandshakeTerms.Allowed(suites, _ => null);
        }

        if (HandBuiltTlsProvider.ToTlsClientCertificate(certificate) is not { } presented)
        {
            certificate.Dispose();
            return OwnHandshakeTerms.Refused(CurlExitCode.SslCertProblem, OwnTls12HandshakeTerms.ClientCertificateUnusable);
        }

        return OwnHandshakeTerms.Allowed(suites, _ => new OwnQuicHandshakeClientCertificate(presented), certificate);
    }
}
