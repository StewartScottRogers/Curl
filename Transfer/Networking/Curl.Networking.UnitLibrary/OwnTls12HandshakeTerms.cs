using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// Works out <see cref="OwnHandshakeTerms" /> from the TLS options for a handler that runs its own TLS 1.2 or DTLS 1.2
/// handshake, such as <c>coaps://</c>, by the rules each curl build applies to its own handshakes (ADR-2054).
/// </summary>
internal static class OwnTls12HandshakeTerms
{
    /// <summary>The refusal when the version range leaves out TLS 1.2.</summary>
    internal const string VersionRuledOut = "the TLS versions allowed (--tlsv1.x, --tls-max, or the system's settings) leave out TLS 1.2, the only one this handshake speaks";

    /// <summary>The refusal when the client certificate given cannot be presented.</summary>
    internal const string ClientCertificateUnusable = "the client certificate's private key cannot sign this handshake";

    /// <summary>Gives the cipher suites the options leave of those the handler can run.</summary>
    /// <param name="options">The options, their version range already narrowed to what the system allows.</param>
    /// <param name="matchesSchannelBuild">Whether <c>--ciphers</c> is read as curl's Schannel build reads it.</param>
    /// <param name="systemRefusal">The failure when the system's own settings leave nothing to offer, or <see langword="null" />.</param>
    /// <param name="runnable">The suites the handler can run, in its order.</param>
    /// <returns>The suites left, or the failure; a refused list comes before the version range, as curl reads them.</returns>
    internal static (IReadOnlyList<ushort> Suites, ConnectResult? Failure) SelectCipherSuites(TlsClientOptions options, bool matchesSchannelBuild, ConnectResult? systemRefusal, IReadOnlyList<ushort> runnable)
    {
        var (suites, failure) = matchesSchannelBuild
            ? SchannelAlgorithmList.OfferedSuites(options.Ciphers, runnable, options.MinimumVersion)
            : SelectOpenSslCipherSuites(options, runnable);
        failure ??= systemRefusal ?? (AllowsTls12(options) ? null : ConnectResult.Failed(CurlExitCode.SslConnectError, VersionRuledOut));
        return (suites ?? runnable, failure);
    }

    /// <summary>Gives the terms once the cipher suites and the client certificate are known.</summary>
    /// <param name="suites">The suites to offer.</param>
    /// <param name="owned">The loaded certificates, disposed with the terms; <see langword="null" /> when none was given.</param>
    /// <param name="presented">The one certificate to present, or <see langword="null" />.</param>
    /// <param name="chooser">Chooses among the store's certificates at the CertificateRequest, or <see langword="null" />.</param>
    /// <param name="refusalOfStapledStatus">Judges the stapled OCSP response, or <see langword="null" /> to ask for none.</param>
    /// <returns>The terms, or exit 58 when a certificate was given and cannot be presented.</returns>
    internal static OwnHandshakeTerms With(IReadOnlyList<ushort> suites, IDisposable? owned, TlsClientCertificate? presented, TlsClientCertificateChooser? chooser, StapledStatusRefusal? refusalOfStapledStatus = null)
    {
        if (chooser is not null)
        {
            return OwnHandshakeTerms.Allowed(suites, authorities => OwnTls12HandshakeClientCertificate.Of(chooser(authorities)), owned, refusalOfStapledStatus: refusalOfStapledStatus);
        }

        if (owned is not null && presented is null)
        {
            owned.Dispose();
            return OwnHandshakeTerms.Refused(CurlExitCode.SslCertProblem, ClientCertificateUnusable);
        }

        return OwnHandshakeTerms.Allowed(suites, _ => OwnTls12HandshakeClientCertificate.Of(presented), owned, refusalOfStapledStatus: refusalOfStapledStatus);
    }

    private static bool AllowsTls12(TlsClientOptions options) =>
        options.MinimumVersion is not TlsVersion.Tls13 && options.MaximumVersion is not (TlsVersion.Tls10 or TlsVersion.Tls11);

    // Without a list from --ciphers or openssl.cnf every suite the handler can run stays, the CCM_8 one CoAP names included,
    // which OpenSSL's default list leaves out. A raised security level takes out the suites below it.
    private static (IReadOnlyList<ushort>? Suites, ConnectResult? Failure) SelectOpenSslCipherSuites(TlsClientOptions options, IReadOnlyList<ushort> runnable)
    {
        var (named, failureMessage) = OpenSslCipherSuites.Select(options.Ciphers, options.Tls13Ciphers, options.SystemPolicy);
        if (failureMessage is not null)
        {
            return (null, ConnectResult.Failed(CurlExitCode.SslCipher, failureMessage));
        }

        var isListGiven = options.Ciphers is not null || options.SystemPolicy.Tls12Suites is not null;
        var securityLevel = OpenSslSecurityLevel.Of(options);
        ushort[] left =
        [
            .. runnable
                .Where(suite => !isListGiven || named!.Contains((System.Net.Security.TlsCipherSuite)suite))
                .Where(suite => securityLevel <= OpenSslSecurityLevel.Default || OfferedSecurityLevel.OfSuite(suite) >= securityLevel),
        ];
        return left.Length == 0
            ? (null, ConnectResult.Failed(CurlExitCode.SslConnectError, TlsFailureMessages.OpenSslNoCiphersAvailable))
            : (left, null);
    }
}
