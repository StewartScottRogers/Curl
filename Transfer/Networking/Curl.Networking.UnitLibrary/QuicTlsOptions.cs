using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;
using Curl.Quic;
using Curl.Tls;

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

    /// <summary>The failure of a hello LibreSSL cannot make the key shares of, as curl words it (BL-7330).</summary>
    internal const string HelloUnwritable = "ngtcp2_conn_writev_stream returned error: ERR_CALLBACK_FAILURE";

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

    /// <summary>
    /// Applies <c>--curves</c> to the groups and key shares a QUIC hello offers, read as the build's TLS library reads it:
    /// LibreSSL in the Windows build (ADR-1923), OpenSSL elsewhere.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <param name="matchesSchannelBuild">Whether the Windows build is matched.</param>
    /// <param name="profile">The hello's own settings.</param>
    /// <returns>The settings, or the failure a refused list ends with.</returns>
    internal static (Tls13ClientSettings? Groups, ConnectResult? Failure) ApplyCurves(TlsClientOptions options, bool matchesSchannelBuild, Tls13ClientSettings profile) =>
        matchesSchannelBuild && options.Curves is { } curves ? ApplyCurvesAsLibreSsl(profile, curves) : ApplyCurvesAsOpenSsl(options, profile);

    private static (Tls13ClientSettings? Groups, ConnectResult? Failure) ApplyCurvesAsLibreSsl(Tls13ClientSettings profile, string curves) =>
        LibreSslGroupList.Parse(curves) is { } offered
            ? (profile with { SupportedGroups = offered.Groups, KeyShareGroups = offered.KeyShares }, null)
            : (null, ConnectResult.Failed(CurlExitCode.SslCipher, TlsFailureMessages.CurvesListRefused(curves)));

    // The same reading the TCP path gives it (BL-6572, STD-385); without --curves the hello's own stay. QUIC always offers
    // TLS 1.3, so the TLS 1.3 failures apply. The lists of the system's openssl.cnf stand where no option does; --sigalgs
    // reaches no QUIC handshake (ADR-1879).
    private static (Tls13ClientSettings? Groups, ConnectResult? Failure) ApplyCurvesAsOpenSsl(TlsClientOptions options, Tls13ClientSettings profile)
    {
        if (options.Curves is null && options.SystemPolicy.KeepsDefaultGroupsAndSignatureAlgorithms)
        {
            return (profile, null);
        }

        var offered = ClientHelloProfile.OpenSsl with
        {
            SupportedGroups = profile.SupportedGroups,
            KeyShareGroups = profile.KeyShareGroups,
            SignatureAlgorithms = profile.SignatureAlgorithms,
        };
        var (applied, failure) = CurvesAndSignatureAlgorithms.Apply(offered, options with { SignatureAlgorithms = null, MaximumVersion = TlsVersion.Tls13 }, matchesSchannelBuild: false, securityLevel: 0);
        return applied is null
            ? (null, failure)
            : (profile with
            {
                SupportedGroups = applied.SupportedGroups,
                KeyShareGroups = applied.KeyShareGroups,
                SignatureAlgorithms = options.SystemPolicy.SignatureAlgorithms is null ? profile.SignatureAlgorithms : applied.SignatureAlgorithms,
            }, null);
    }

    /// <summary>Tells whether the build's library can write a hello: LibreSSL fails to write one that needs a key share on a curve it cannot make one for (BL-7330).</summary>
    /// <param name="tls">The hello's settings.</param>
    /// <param name="matchesSchannelBuild">Whether the Windows build is matched.</param>
    /// <returns><see langword="true" /> when it can.</returns>
    internal static bool CanWriteHelloWith(Tls13ClientSettings tls, bool matchesSchannelBuild) =>
        !matchesSchannelBuild || tls.KeyShareGroups.All(TlsNamedGroup.CanLibreSslShare);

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
    /// <param name="refusalOfStapledStatus">Judges the stapled OCSP response, which the terms hold only under <c>--cert-status</c>.</param>
    /// <param name="issuers">Adds the issuer its trust anchors list to the <c>--cert</c> certificate, as <c>--http3</c> does (ADR-1735); <see langword="null" /> adds none.</param>
    /// <returns>The terms, or the refusal: exit 53 or 66 for <c>--engine</c>, 35 for the version, 59 for the cipher suites or the curves, 58 for the certificate.</returns>
    internal static OwnHandshakeTerms TermsOfOwnHandshake(TlsClientOptions options, bool matchesSchannelBuild, StapledStatusRefusal refusalOfStapledStatus, ServerCertificateVerification? issuers = null)
    {
        if (RefusalBeforeTheLists(options, matchesSchannelBuild) is { } refusal)
        {
            return refusal;
        }

        var (suites, suiteFailure) = SelectCipherSuites(options);
        if (suiteFailure is not null)
        {
            return OwnHandshakeTerms.Refused(CurlExitCode.SslCipher, suiteFailure);
        }

        var (groups, groupFailure) = SelectGroups(options, matchesSchannelBuild);
        if (groupFailure is not null)
        {
            return OwnHandshakeTerms.Refused(groupFailure.ExitCode, groupFailure.ErrorMessage!);
        }

        var (certificate, certificateFailure) = LoadClientCertificate(options, matchesSchannelBuild);
        return certificateFailure is not null
            ? OwnHandshakeTerms.Refused(certificateFailure.ExitCode, certificateFailure.ErrorMessage!)
            : With(suites, groups, certificate, options.RequiresCertificateStatusOfOwnHandshake ? refusalOfStapledStatus : null,
                IssuerAdder(options, matchesSchannelBuild, issuers));
    }

    // The engine comes before everything, as for --http3, then the version.
    private static OwnHandshakeTerms? RefusalBeforeTheLists(TlsClientOptions options, bool matchesSchannelBuild)
    {
        if (OpenSslEngineLoad.Failure(options.Engine, matchesSchannelBuild) is var (engineExitCode, engineMessage))
        {
            return OwnHandshakeTerms.Refused(engineExitCode, engineMessage);
        }

        return ExcludesTls13(options) ? OwnHandshakeTerms.Refused(CurlExitCode.SslConnectError, VersionRuledOut) : null;
    }

    private static Func<TlsClientCertificate, TlsClientCertificate>? IssuerAdder(TlsClientOptions options, bool matchesSchannelBuild, ServerCertificateVerification? issuers) =>
        issuers is null ? null : presented => issuers.WithIssuerFromItsAnchors(presented, SecurityLevel(options, matchesSchannelBuild));

    // The groups a handler's hello offers, which is the OpenSSL build's in both builds.
    private static (OfferedTlsGroups? Groups, ConnectResult? Failure) SelectGroups(TlsClientOptions options, bool matchesSchannelBuild)
    {
        var (applied, failure) = ApplyCurves(options, matchesSchannelBuild, QuicClientSettings.CreateOpenSslTlsSettings(serverName: null));
        if (applied is null)
        {
            return (null, failure);
        }

        return CanWriteHelloWith(applied, matchesSchannelBuild)
            ? (new OfferedTlsGroups(applied.SupportedGroups, applied.KeyShareGroups), null)
            : (null, ConnectResult.Failed(CurlExitCode.SendError, HelloUnwritable));
    }

    /// <summary>Gives the terms once the cipher suites, the groups and the client certificate are known.</summary>
    /// <param name="suites">The suites to offer.</param>
    /// <param name="groups">The groups to offer.</param>
    /// <param name="certificate">The loaded certificate, disposed with the terms; <see langword="null" /> when none was given.</param>
    /// <param name="refusalOfStapledStatus">Judges the stapled OCSP response, or <see langword="null" /> to ask for none.</param>
    /// <param name="completeChain">Gives the chain to send for the certificate; <see langword="null" /> sends it as loaded.</param>
    /// <returns>The terms, or exit 58 when a certificate was given and its key cannot sign.</returns>
    internal static OwnHandshakeTerms With(IReadOnlyList<ushort> suites, OfferedTlsGroups? groups, X509Certificate2? certificate, StapledStatusRefusal? refusalOfStapledStatus, Func<TlsClientCertificate, TlsClientCertificate>? completeChain = null)
    {
        if (certificate is null)
        {
            return OwnHandshakeTerms.Allowed(suites, _ => null, groups: groups, refusalOfStapledStatus: refusalOfStapledStatus);
        }

        if (HandBuiltTlsProvider.ToTlsClientCertificate(certificate) is not { } presented)
        {
            certificate.Dispose();
            return OwnHandshakeTerms.Refused(CurlExitCode.SslCertProblem, OwnTls12HandshakeTerms.ClientCertificateUnusable);
        }

        TlsClientCertificate sent = completeChain is null ? presented : completeChain(presented);
        return OwnHandshakeTerms.Allowed(suites, _ => new OwnQuicHandshakeClientCertificate(sent), certificate, groups, refusalOfStapledStatus);
    }
}
