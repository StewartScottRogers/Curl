using System.Collections.Frozen;
using Curl.Api.Options.Tls;
using Curl.Networking;
using HttpVersion = Curl.Api.Options.Http.HttpVersion;

namespace Curl.Engine;

/// <summary>
/// Maps an option group's <see cref="EasyTlsOptions" /> onto the <see cref="TlsClientOptions" />
/// an <see cref="SslStreamTlsProvider" /> applies: the target's, an HTTPS proxy's and the
/// DNS-over-HTTPS server's (ADR-0514, BL-2324).
/// </summary>
internal static class TlsClientOptionsMapping
{
    // The lowest versions the record names, and the TlsVersion each is to the provider; CURL_SSLVERSION_TLSv1 is TLS 1.0 or later.
    private static readonly FrozenDictionary<SslVersion, TlsVersion> TlsVersionsBySslVersion =
        new Dictionary<SslVersion, TlsVersion>
        {
            [SslVersion.Tls1] = TlsVersion.Tls10,
            [SslVersion.Tls10] = TlsVersion.Tls10,
            [SslVersion.Tls11] = TlsVersion.Tls11,
            [SslVersion.Tls12] = TlsVersion.Tls12,
            [SslVersion.Tls13] = TlsVersion.Tls13,
        }.ToFrozenDictionary();

    // The ceilings the record names, and the TlsVersion each is to the provider.
    private static readonly FrozenDictionary<SslVersionMaximum, TlsVersion> TlsVersionsBySslVersionMaximum =
        new Dictionary<SslVersionMaximum, TlsVersion>
        {
            [SslVersionMaximum.Tls10] = TlsVersion.Tls10,
            [SslVersionMaximum.Tls11] = TlsVersion.Tls11,
            [SslVersionMaximum.Tls12] = TlsVersion.Tls12,
            [SslVersionMaximum.Tls13] = TlsVersion.Tls13,
        }.ToFrozenDictionary();

    /// <summary>
    /// Maps the target's TLS options: <see cref="EasyTlsOptions.Origin" />'s verification (<c>-k</c>
    /// turns <see cref="TlsPeerOptions.VerifyPeer" /> off, as <see cref="TlsClientOptions.Insecure" />),
    /// CA file and directory, client certificate, key, their types and pass phrase, cipher lists,
    /// pinned public key, revocation list, versions (<see cref="ToTlsVersion(SslVersion)" /> and
    /// <see cref="ToTlsVersion(SslVersionMaximum)" />) and <c>CURLSSLOPT_*</c> bits
    /// (<see cref="SslOptions.NoRevoke" />, <see cref="SslOptions.RevokeBestEffort" />,
    /// <see cref="SslOptions.EarlyData" />, <see cref="SslOptions.AutoClientCert" /> and
    /// <see cref="SslOptions.AllowBeast" />); and the record's <see cref="EasyTlsOptions.EllipticCurves" />,
    /// <see cref="EasyTlsOptions.SignatureAlgorithms" />, the three Encrypted Client Hello members,
    /// <see cref="EasyTlsOptions.Engine" />, <see cref="EasyTlsOptions.VerifyStatus" />,
    /// <see cref="EasyTlsOptions.ResumesOnlyFtpControlSession" /> and
    /// <see cref="EasyTlsOptions.SessionIdCache" /> negated as <see cref="TlsClientOptions.NoSessionId" />.
    /// <see cref="SslOptions.NativeCa" /> (<c>--ca-native</c>) maps to nothing: without <c>--cacert</c>
    /// the provider already verifies against the operating system's store, and with it curl 8.21.0
    /// still verifies against the file on both builds (measured, ADR-0124); only <see cref="ForQuic" /> passes it on. The record's
    /// <see cref="TlsPeerOptions.Certificate" /> and <see cref="TlsPeerOptions.KeyPassword" /> arrive
    /// already split from <c>-E</c> (ADR-0514), so they are copied as they are; an encrypted PEM key given
    /// without one is asked for on the terminal, <see cref="TerminalPemPassPhrasePrompt.Instance" /> (ADR-0948).
    /// </summary>
    /// <param name="tls">The option group's TLS options.</param>
    /// <param name="useAlpn">Whether ALPN is offered: <see langword="false" /> under <c>--no-alpn</c>, which is not on the TLS record (ADR-0514).</param>
    /// <param name="sslSessionsFile">The <c>--ssl-sessions</c> file, the tool's own and not on the TLS record (ADR-0514), or <see langword="null" />.</param>
    /// <param name="httpVersion">The option group's HTTP version, which decides whether the Schannel build checks <c>--cert-status</c> (<see cref="WithStatusCheckedUnderHttp3" />).</param>
    /// <param name="readEnvironmentVariable">
    /// Reads the run's environment for <c>SSLKEYLOGFILE</c> (<see cref="KeyLogFileFromEnvironment" />): the
    /// conformance harness's in-process run gives its case's <c>&lt;setenv&gt;</c> here (BL-2716);
    /// <see langword="null" /> for the process's environment.
    /// </param>
    /// <returns>The target's TLS settings.</returns>
    /// <param name="tracesHandshakeMessages">Whether <c>-v</c> or <c>--trace</c> prints the transfer, so the OpenSSL build traces its handshake messages (<see cref="TlsClientOptions.TracesHandshakeMessages" />, ADR-0985, BL-4047).</param>
    internal static TlsClientOptions Of(EasyTlsOptions tls, bool useAlpn, string? sslSessionsFile, HttpVersion httpVersion, Func<string, string?>? readEnvironmentVariable = null, bool tracesHandshakeMessages = false)
    {
        TlsPeerOptions origin = tls.Origin;
        TlsClientOptions options = new(
            !origin.VerifyPeer,
            ToTlsVersion(origin.SslVersion),
            origin.CertificateAuthorityFile,
            origin.CertificateAuthorityPath,
            origin.Certificate,
            origin.Key,
            origin.CipherList,
            origin.Tls13Ciphers,
            origin.CertificateType,
            origin.KeyType,
            origin.KeyPassword,
            origin.SslOptions.HasFlag(SslOptions.NoRevoke),
            origin.SslOptions.HasFlag(SslOptions.RevokeBestEffort),
            useAlpn,
            ToTlsVersion(origin.SslVersionMaximum),
            tls.EllipticCurves,
            tls.SignatureAlgorithms,
            origin.SslOptions.HasFlag(SslOptions.EarlyData),
            tls.EncryptedClientHello,
            tls.EncryptedClientHelloPublicName,
            tls.EncryptedClientHelloConfigList,
            sslSessionsFile,
            tls.Engine,
            RequiresCertificateStatus(tls.VerifyStatus, OperatingSystem.IsWindows()),
            origin.SslOptions.HasFlag(SslOptions.AutoClientCert),
            origin.PinnedPublicKey,
            origin.RevocationListFile,
            !tls.SessionIdCache,
            origin.SslOptions.HasFlag(SslOptions.AllowBeast),
            KeyLogFile(readEnvironmentVariable),
            ChecksHostNameWhenInsecure(origin),
            origin.CertificateAuthorityBlob,
            TerminalPemPassPhrasePrompt.Instance,
            tracesHandshakeMessages,
            origin.CertificateBlob,
            origin.KeyBlob,
            tls.ResumesOnlyFtpControlSession)
        {
            RequiresCertificateStatusOfOwnQuicHandshake = tls.VerifyStatus,
        };
        return WithStatusCheckedUnderHttp3(options, tls.VerifyStatus, httpVersion, OperatingSystem.IsWindows());
    }

    /// <summary>
    /// Maps the TLS options of the handshake to an HTTPS proxy, which curl 8.21.0 keeps apart from the
    /// target's (measured, ADR-0061): <see cref="EasyTlsOptions.Proxy" />'s verification, CA file and
    /// directory (which already falls back to <c>--capath</c>, ADR-0514), client certificate, key, their
    /// types and pass phrase, cipher lists, pinned public key, revocation list, minimum version
    /// (<c>--proxy-tlsv1</c>) and its <see cref="SslOptions.AutoClientCert" /> and
    /// <see cref="SslOptions.AllowBeast" /> bits; <see cref="EasyTlsOptions.SessionIdCache" /> negated as
    /// <see cref="TlsClientOptions.NoSessionId" />, and <see cref="EasyTlsOptions.ResumesOnlyFtpControlSession" />, as for the target (BL-713, ADR-1690); and
    /// <paramref name="useAlpn" />, since curl 8.21.0 offers no ALPN to the proxy under <c>--no-alpn</c>
    /// (measured, ADR-0190, BL-871). <c>--proxy-ca-native</c> maps to nothing, as <c>--ca-native</c> does
    /// (ADR-0124); every other setting is its default. Neither the target's minimum nor <c>--tls-max</c>
    /// reaches the proxy: curl 8.21.0 completes the handshake with a TLS 1.2-only HTTPS proxy under
    /// <c>--tlsv1.3</c> and under <c>--tls-max 1.1</c> (measured, BL-502).
    /// </summary>
    /// <param name="tls">The option group's TLS options.</param>
    /// <param name="useAlpn">Whether ALPN is offered: <see langword="false" /> under <c>--no-alpn</c>.</param>
    /// <param name="readEnvironmentVariable">Reads the run's environment for <c>SSLKEYLOGFILE</c>, as for <see cref="Of" />; <see langword="null" /> for the process's.</param>
    /// <returns>The HTTPS proxy's TLS settings.</returns>
    /// <param name="tracesHandshakeMessages">Whether <c>-v</c> or <c>--trace</c> prints the transfer, as for <see cref="Of" />.</param>
    internal static TlsClientOptions ProxyOf(EasyTlsOptions tls, bool useAlpn, Func<string, string?>? readEnvironmentVariable = null, bool tracesHandshakeMessages = false)
    {
        TlsPeerOptions proxy = tls.Proxy;
        return new(
            Insecure: !proxy.VerifyPeer,
            MinimumVersion: ToTlsVersion(proxy.SslVersion),
            CaCertificateFile: proxy.CertificateAuthorityFile,
            CaCertificateDirectory: proxy.CertificateAuthorityPath,
            ClientCertificate: proxy.Certificate,
            PrivateKey: proxy.Key,
            Ciphers: proxy.CipherList,
            Tls13Ciphers: proxy.Tls13Ciphers,
            CertificateType: proxy.CertificateType,
            PrivateKeyType: proxy.KeyType,
            Passphrase: proxy.KeyPassword,
            AutoClientCertificate: proxy.SslOptions.HasFlag(SslOptions.AutoClientCert),
            PinnedPublicKey: proxy.PinnedPublicKey,
            CertificateRevocationListFile: proxy.RevocationListFile,
            UseAlpn: useAlpn,
            NoSessionId: !tls.SessionIdCache,
            AllowBeast: proxy.SslOptions.HasFlag(SslOptions.AllowBeast),
            KeyLogFile: KeyLogFile(readEnvironmentVariable),
            ChecksHostNameWhenInsecure: ChecksHostNameWhenInsecure(proxy),
            CaCertificateBlob: proxy.CertificateAuthorityBlob,
            PemPassPhrasePrompt: TerminalPemPassPhrasePrompt.Instance,
            TracesHandshakeMessages: tracesHandshakeMessages,
            ResumesOnlyFtpControlSession: tls.ResumesOnlyFtpControlSession,
            Engine: tls.Engine);
    }

    /// <summary>
    /// Whether the name is still checked with the peer not verified: libcurl's <c>CURLOPT_SSL_VERIFYPEER</c> 0
    /// with <c>CURLOPT_SSL_VERIFYHOST</c> on (upstream test2118, ADR-0703). <c>-k</c> turns both off.
    /// </summary>
    /// <param name="peer">The origin's or the proxy's verification settings.</param>
    /// <returns><see langword="true" /> when <see cref="TlsPeerOptions.VerifyPeer" /> is off and <see cref="TlsPeerOptions.VerifyHost" /> on.</returns>
    internal static bool ChecksHostNameWhenInsecure(TlsPeerOptions peer) => !peer.VerifyPeer && peer.VerifyHost;

    /// <summary>
    /// Whether the stapled certificate status is asked for and checked over TCP when HTTP/3 is not asked for: <c>--cert-status</c>
    /// (<c>CURLOPT_SSL_VERIFYSTATUS</c>) on the OpenSSL build only. curl 8.22.0's Schannel build
    /// ignores it, a server stapling no OCSP response completing the transfer (measured, ADR-0795).
    /// </summary>
    /// <param name="verifyStatus"><see cref="EasyTlsOptions.VerifyStatus" />.</param>
    /// <param name="matchesSchannelBuild">Whether the platform's curl is the Schannel build (Windows).</param>
    /// <returns><see langword="true" /> when <paramref name="verifyStatus" /> is set outside the Schannel build.</returns>
    internal static bool RequiresCertificateStatus(bool verifyStatus, bool matchesSchannelBuild) => verifyStatus && !matchesSchannelBuild;

    /// <summary>
    /// Has the Schannel build check <c>--cert-status</c> over TCP too when the group asks for HTTP/3, so a transfer whose QUIC
    /// is blocked is held to the check it would have met over QUIC, and <c>--doh-cert-status</c> on the DoH server's connections,
    /// which are always TCP. Only curl's LibreSSL build has <c>--http3</c> on Windows, and it
    /// checks the status on the connection it falls back to and on the DoH server's (measured with curl 8.24.0, ADR-1822, ADR-1840). As over QUIC, the stapled
    /// status then answers for a <c>--cacert</c> chain's revocation in place of Schannel's online check, which that build has not.
    /// </summary>
    /// <param name="overTcp">The settings without the check.</param>
    /// <param name="verifyStatus"><see cref="EasyTlsOptions.VerifyStatus" />, or <see cref="EasyTlsOptions.DohVerifyStatus" /> for the DoH server.</param>
    /// <param name="httpVersion">The option group's HTTP version.</param>
    /// <param name="matchesSchannelBuild">Whether the platform's curl is the Schannel build (Windows).</param>
    /// <returns><paramref name="overTcp" />, asking for the status under <c>--http3</c> and <c>--http3-only</c> on the Schannel build.</returns>
    internal static TlsClientOptions WithStatusCheckedUnderHttp3(TlsClientOptions overTcp, bool verifyStatus, HttpVersion httpVersion, bool matchesSchannelBuild) =>
        verifyStatus && matchesSchannelBuild && httpVersion is HttpVersion.Http3 or HttpVersion.Http3Only
            ? overTcp with
            {
                RequireCertificateStatus = true,
                SkipRevocationCheck = overTcp.SkipRevocationCheck || overTcp.CaCertificateFile is not null || overTcp.CaCertificateBlob is not null,
            }
            : overTcp;

    /// <summary>
    /// Gives the target's TLS settings to a QUIC connect. curl's Windows build runs QUIC on LibreSSL, so <c>--cert-status</c> is
    /// checked there although Schannel ignores it over TCP (measured with curl 8.24.0, ADR-1795), and <c>--ca-native</c> decides
    /// whether <c>--capath</c> replaces the Windows stores (ADR-1796). It also takes the CA file and directory from the environment,
    /// which Schannel does not (ADR-1896).
    /// </summary>
    /// <param name="overTcp">The settings <see cref="Of" /> gave.</param>
    /// <param name="tls">The option group's TLS options.</param>
    /// <param name="caFile">The CA file to trust over QUIC alone when <paramref name="overTcp" /> names none, or <see langword="null" />.</param>
    /// <param name="caDirectory">The CA directory to trust over QUIC alone when <paramref name="overTcp" /> names none, or <see langword="null" />.</param>
    /// <returns>The settings, asking for the certificate status whenever <see cref="EasyTlsOptions.VerifyStatus" /> is set, and naming <see cref="SslOptions.NativeCa" />.</returns>
    internal static TlsClientOptions ForQuic(TlsClientOptions overTcp, EasyTlsOptions tls, string? caFile = null, string? caDirectory = null) =>
        overTcp with
        {
            RequireCertificateStatus = tls.VerifyStatus,
            UsesNativeCaStore = tls.Origin.SslOptions.HasFlag(SslOptions.NativeCa),
            CaCertificateFile = overTcp.CaCertificateFile ?? caFile,
            CaCertificateDirectory = overTcp.CaCertificateDirectory ?? caDirectory,
        };

    /// <summary>Says whether <paramref name="options" /> name a CA file, a CA directory or a CA blob to trust (<c>--cacert</c>, <c>--capath</c>), in place of the system store alone (BL-6393).</summary>
    /// <param name="options">The origin's TLS options.</param>
    /// <returns><see langword="true" /> when any of the three is set.</returns>
    internal static bool NamesCertificateAuthority(TlsClientOptions options) =>
        options.CaCertificateFile is not null || options.CaCertificateDirectory is not null || options.CaCertificateBlob is not null;

    /// <summary>
    /// Maps the TLS options that reach the DNS-over-HTTPS server onto the <see cref="TlsClientOptions" />
    /// its handshakes apply (ADR-0152, BL-642): the ones curl 8.21.0's <c>lib/doh.c</c> copies onto each
    /// DoH transfer, of which <c>--cacert</c> and <c>--ssl-no-revoke</c> were measured to reach it, and
    /// the two DoH options themselves. <c>-k</c> and <c>--cert-status</c> never reach it (measured).
    /// </summary>
    /// <param name="tls">The option group's TLS options.</param>
    /// <param name="httpVersion">The option group's HTTP version, which decides whether the Schannel build checks <c>--doh-cert-status</c> (<see cref="WithStatusCheckedUnderHttp3" />).</param>
    /// <param name="matchesSchannelBuild">Whether the platform's curl is the Schannel build (Windows).</param>
    /// <returns>
    /// <see cref="EasyTlsOptions.DohVerifyPeer" /> negated as <see cref="TlsClientOptions.Insecure" />,
    /// <see cref="EasyTlsOptions.DohVerifyStatus" /> as <see cref="TlsClientOptions.RequireCertificateStatus" />, which the
    /// Schannel build ignores as it does <c>--cert-status</c> (measured, CGR-154, ADR-0795) unless the group asks for HTTP/3 (ADR-1840),
    /// and the origin's CA file and directory, revocation list, <see cref="SslOptions.NoRevoke" />,
    /// <see cref="SslOptions.RevokeBestEffort" /> and <see cref="SslOptions.AutoClientCert" />, and
    /// <see cref="EasyTlsOptions.EllipticCurves" /> and <see cref="EasyTlsOptions.ResumesOnlyFtpControlSession" /> (ADR-1703), verbatim; every other setting is its default, so ALPN
    /// offers <c>http/1.1</c> only.
    /// </returns>
    internal static TlsClientOptions DohOf(EasyTlsOptions tls, HttpVersion httpVersion, bool matchesSchannelBuild)
    {
        TlsPeerOptions origin = tls.Origin;
        TlsClientOptions options = new(
            Insecure: !tls.DohVerifyPeer,
            CaCertificateFile: origin.CertificateAuthorityFile,
            CaCertificateDirectory: origin.CertificateAuthorityPath,
            SkipRevocationCheck: origin.SslOptions.HasFlag(SslOptions.NoRevoke),
            RevocationCheckBestEffort: origin.SslOptions.HasFlag(SslOptions.RevokeBestEffort),
            Curves: tls.EllipticCurves,
            RequireCertificateStatus: RequiresCertificateStatus(tls.DohVerifyStatus, matchesSchannelBuild),
            AutoClientCertificate: origin.SslOptions.HasFlag(SslOptions.AutoClientCert),
            CertificateRevocationListFile: origin.RevocationListFile,
            KeyLogFile: KeyLogFile(null),
            CaCertificateBlob: origin.CertificateAuthorityBlob,
            ResumesOnlyFtpControlSession: tls.ResumesOnlyFtpControlSession);
        return WithStatusCheckedUnderHttp3(options, tls.DohVerifyStatus, httpVersion, matchesSchannelBuild);
    }

    /// <summary>Maps a lowest TLS version from the record onto the one the TLS provider applies.</summary>
    /// <param name="sslVersion">The origin's or the proxy's <see cref="TlsPeerOptions.SslVersion" />.</param>
    /// <returns>
    /// <see cref="TlsVersion.Tls10" /> for <see cref="SslVersion.Tls1" /> and <see cref="SslVersion.Tls10" />,
    /// <see cref="TlsVersion.Tls11" />, <see cref="TlsVersion.Tls12" /> and <see cref="TlsVersion.Tls13" /> for
    /// their own, and <see cref="TlsVersion.SystemDefault" /> for <see cref="SslVersion.Default" /> or any other
    /// value (ADR-0514).
    /// </returns>
    internal static TlsVersion ToTlsVersion(SslVersion sslVersion) =>
        TlsVersionsBySslVersion.GetValueOrDefault(sslVersion, TlsVersion.SystemDefault);

    /// <summary>Maps a TLS version ceiling from the record onto the one the TLS provider applies.</summary>
    /// <param name="sslVersionMaximum">The origin's <see cref="TlsPeerOptions.SslVersionMaximum" />.</param>
    /// <returns>
    /// <see cref="TlsVersion.Tls10" /> to <see cref="TlsVersion.Tls13" /> for their own, and
    /// <see cref="TlsVersion.SystemDefault" /> for <see cref="SslVersionMaximum.None" />,
    /// <see cref="SslVersionMaximum.Default" /> or any other value.
    /// </returns>
    internal static TlsVersion ToTlsVersion(SslVersionMaximum sslVersionMaximum) =>
        TlsVersionsBySslVersionMaximum.GetValueOrDefault(sslVersionMaximum, TlsVersion.SystemDefault);

    /// <summary>
    /// Reads the file the OpenSSL build logs TLS secrets to from <c>SSLKEYLOGFILE</c>, for the target's,
    /// an HTTPS proxy's and the DoH server's handshakes alike, as OpenSSL's key-log callback serves every
    /// connection of the process (BL-2327, ADR-0518).
    /// </summary>
    /// <param name="readEnvironmentVariable">Reads an environment variable, <see langword="null" /> when unset.</param>
    /// <param name="matchesSchannelBuild"><see langword="true" /> on Windows, whose Schannel build ignores the variable.</param>
    /// <returns>The variable's value, or <see langword="null" /> when it is unset or empty or the build is Schannel's.</returns>
    internal static string? KeyLogFileFromEnvironment(Func<string, string?> readEnvironmentVariable, bool matchesSchannelBuild) =>
        !matchesSchannelBuild && readEnvironmentVariable("SSLKEYLOGFILE") is { Length: > 0 } path ? path : null;

    private static string? KeyLogFile(Func<string, string?>? readEnvironmentVariable) =>
        KeyLogFileFromEnvironment(readEnvironmentVariable ?? Environment.GetEnvironmentVariable, OperatingSystem.IsWindows());
}
