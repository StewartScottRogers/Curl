using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// Verifies a server's certificate as curl does, for both TLS clients (ADR-0140, "The
/// verification hand-off"): reads the trust anchors <c>--cacert</c> and <c>--capath</c>
/// name, takes what <see cref="SslPolicyErrors" /> a chain has, drops what curl tolerates,
/// applies the name check the build runs, and says whether the certificate is accepted and,
/// if not, the exit code and message. <see cref="SslStreamTlsProvider" /> calls it from its
/// validation callback and <see cref="HandBuiltCertificateVerifier" /> from the hand-built
/// client's, so <c>-k</c>, exit 60 and every message are the same on both paths.
/// </summary>
/// <param name="options">The settings the handshake runs with.</param>
/// <param name="matchesSchannelBuild">
/// <see langword="true" /> to behave like curl's Schannel build, <see langword="false" /> like
/// its OpenSSL build.
/// </param>
/// <param name="timeProvider">Dates the OpenSSL verify result's validity checks.</param>
internal sealed partial class ServerCertificateVerification(TlsClientOptions options, bool matchesSchannelBuild, TimeProvider timeProvider)
{
    private static readonly Oid ServerAuthentication = new("1.3.6.1.5.5.7.3.1");

    /// <summary>
    /// The Schannel build's message for exit 35 when a revocation status could not be fetched
    /// and the chain is flagged offline (BL-3252; Windows' own text for 0x80092013).
    /// </summary>
    internal const string SchannelRevocationOffline =
        "schannel: next InitializeSecurityContext failed: CRYPT_E_REVOCATION_OFFLINE (0x80092013) - The revocation function was unable to check revocation because the revocation server was offline.";

    /// <summary>
    /// The Schannel build's message for exit 35 when a revocation status could not be fetched
    /// (BL-3252; Windows' own text for 0x80092012).
    /// </summary>
    internal const string SchannelNoRevocationCheck =
        "schannel: next InitializeSecurityContext failed: CRYPT_E_NO_REVOCATION_CHECK (0x80092012) - The revocation function was unable to check revocation for the certificate.";

    /// <summary>
    /// The Schannel build's message for exit 35 when, checked against the system store, a
    /// certificate in the server's chain is revoked (curl 8.22.0, measured, BL-3215).
    /// </summary>
    internal const string SchannelCertificateRevoked =
        "schannel: next InitializeSecurityContext failed: CRYPT_E_REVOKED (0x80092010) - The certificate is revoked.";

    /// <summary>
    /// Reads a chain's <see cref="X509Chain.ChainStatus" />, none without a chain, for
    /// <see cref="SchannelRevocationRefusal" />. A test seam: a revoked status cannot be built
    /// without a revocation server, so tests replace it.
    /// </summary>
    internal Func<X509Chain?, X509ChainStatus[]> ReadChainStatus { get; init; } = chain => chain?.ChainStatus ?? [];

    /// <summary>
    /// Reads the statuses of every chain element but the last, the trust anchor. A test seam,
    /// like <see cref="ReadChainStatus" />.
    /// </summary>
    internal Func<X509Chain, X509ChainStatus[]> ReadCertificatesBelowAnchorStatus { get; init; } = chain =>
        chain.ChainElements.Cast<X509ChainElement>().Take(AnchorIndexOf(chain)).SelectMany(element => element.ChainElementStatus).ToArray();

    /// <summary>
    /// Reads the statuses of the intermediates: every chain element between the server's own
    /// certificate and the trust anchor, the certificates a stapled OCSP response does not
    /// answer for. A test seam, like <see cref="ReadChainStatus" />.
    /// </summary>
    internal Func<X509Chain, X509ChainStatus[]> ReadIntermediatesBelowAnchorStatus { get; init; } = chain =>
        chain.ChainElements.Cast<X509ChainElement>().Take(AnchorIndexOf(chain)).Skip(1).SelectMany(element => element.ChainElementStatus).ToArray();

    /// <summary>
    /// The CA bundles curl's <c>configure</c> looks for, in its order, the first that exists
    /// being the OpenSSL build's built-in bundle (ADR-1168).
    /// </summary>
    internal static readonly string[] ConfigureCaBundleCandidates =
    [
        "/etc/ssl/certs/ca-certificates.crt",
        "/etc/pki/tls/certs/ca-bundle.crt",
        "/usr/share/ssl/certs/ca-bundle.crt",
        "/usr/local/share/certs/ca-root-nss.crt",
        "/etc/ssl/cert.pem",
    ];

    /// <summary>
    /// Reads a process environment variable, for <see cref="DefaultCaBundleFile" />. A test seam.
    /// </summary>
    internal Func<string, string?> ReadEnvironmentVariable { get; init; } = Environment.GetEnvironmentVariable;

    /// <summary>
    /// The bundles <see cref="DefaultCaBundleFile" /> looks for, in order. A test seam.
    /// </summary>
    internal IReadOnlyList<string> DefaultCaBundleCandidates { get; init; } = ConfigureCaBundleCandidates;

    private string? _defaultCaBundleFile;

    private bool _defaultCaBundleFileFound;

    /// <summary>
    /// The built-in CA bundle the OpenSSL build trusts in place of the system store, or
    /// <see langword="null" /> for none (ADR-1168). It is trusted beside <c>--capath</c>, which replaces the default hashed
    /// directory and not the bundle, whatever the environment names (ADR-1869). Without <c>--capath</c>, .NET's OpenSSL store reads
    /// <c>SSL_CERT_FILE</c> and <c>SSL_CERT_DIR</c> itself, and either set to the empty string
    /// leaves it with nothing, where curl's built-in bundle does not depend on them: then, and
    /// only in the OpenSSL build without <c>--cacert</c>, the first of
    /// <see cref="DefaultCaBundleCandidates" /> that exists is read as curl reads its bundle.
    /// </summary>
    internal string? DefaultCaBundleFile
    {
        get
        {
            if (!_defaultCaBundleFileFound)
            {
                _defaultCaBundleFile = FindDefaultCaBundleFile();
                _defaultCaBundleFileFound = true;
            }

            return _defaultCaBundleFile;
        }
    }

    // A host that sets no CA option (Curl.Api) gets what the console's CaCertificateEnvironment gives
    // its options: CURL_CA_BUNDLE names the CA file (BL-5642), and does not beside --capath (ADR-1869).
    private string? FindDefaultCaBundleFile() =>
        ReadsNoCaBundle || NamesItsOwnRoots || options.Insecure
            ? null
            : options.CaCertificateDirectory is null ? DefaultCaBundleFileWithoutADirectory() : FirstExistingBuiltInBundle();

    private string? DefaultCaBundleFileWithoutADirectory() =>
        IsProxy ? BuiltInBundleForAProxy() : NonEmptyCurlCaBundle() ?? BuiltInBundleForAnEmptiedSystemStore();

    // The Windows builds have no bundle file of their own.
    private bool ReadsNoCaBundle => matchesSchannelBuild || TrustsOwnRootsBesideTheWindowsStores;

    /// <summary>
    /// Whether the handshake is with an HTTPS proxy. The OpenSSL build then verifies the proxy
    /// against its built-in bundle, never the file <c>CURL_CA_BUNDLE</c> or <c>SSL_CERT_FILE</c>
    /// names, which is for the target (BL-5828); <c>SSL_CERT_DIR</c> still reaches it.
    /// </summary>
    internal bool IsProxy { get; init; }

    private string? BuiltInBundleForAProxy() =>
        string.IsNullOrEmpty(ReadEnvironmentVariable("SSL_CERT_DIR")) ? FirstExistingBuiltInBundle() : null;

    private string? NonEmptyCurlCaBundle() =>
        ReadEnvironmentVariable("CURL_CA_BUNDLE") is { Length: > 0 } bundle ? bundle : null;

    private string? BuiltInBundleForAnEmptiedSystemStore() =>
        EmptiesSystemStore() ? FirstExistingBuiltInBundle() : null;

    private string? FirstExistingBuiltInBundle() => DefaultCaBundleCandidates.FirstOrDefault(PathAsGivenFiles.ForProcess.FileExists);

    private bool EmptiesSystemStore() =>
        ReadEnvironmentVariable("SSL_CERT_FILE") is "" || ReadEnvironmentVariable("SSL_CERT_DIR") is "";

    /// <summary>
    /// Gets whether the <c>--capath</c> directory's roots are the only ones trusted, not the system store's beside them: a QUIC
    /// connect of curl's Windows build with <c>--capath</c> alone (measured with curl 8.24.0, ADR-1796).
    /// </summary>
    internal bool TrustsCaCertificateDirectoryAlone { get; init; }

    /// <summary>
    /// Gets whether the <c>--cacert</c> and <c>--capath</c> roots are trusted beside the Windows stores: a QUIC connect of curl's
    /// Windows build with <c>--ca-native</c>, judged as the OpenSSL build judges but for the revocation check the Windows stores
    /// have elsewhere (measured with curl 8.24.0, ADR-1867). So is a connect with <c>--crlfile</c> and no root given, which adds none:
    /// the lists apply to a chain the Windows stores trust (ADR-1897).
    /// </summary>
    internal bool TrustsOwnRootsBesideTheWindowsStores { get; init; }

    /// <summary>
    /// Gets whether <see cref="ReadTrustAnchors" /> passed over a <c>--cacert</c> file it could not use, and the <c>--capath</c>
    /// with it, as curl does beside the Windows stores.
    /// </summary>
    internal bool IgnoredUnusableCaCertificates { get; private set; }

    // --cacert, or --capath alone where it replaces the system store.
    private bool NamesItsOwnRoots => (options.HasCaCertificates && !TrustsOwnRootsBesideTheWindowsStores) || TrustsCaCertificateDirectoryAlone;

    // The options' own roots, or else the built-in bundle. The OpenSSL build never trusts the system store beside --capath:
    // without a bundle the directory is all there is (ADR-1869).
    private bool HasCaCertificates => NamesItsOwnRoots || DefaultCaBundleFile is not null || (!ReadsNoCaBundle && options.CaCertificateDirectory is not null);

    /// <summary>
    /// The CA file the chain is verified against, <c>--cacert</c>'s or else <see cref="DefaultCaBundleFile" />, or
    /// <see langword="null" /> for the system store.
    /// </summary>
    internal string? CaCertificateFile => options.CaCertificateFile ?? DefaultCaBundleFile;

    /// <summary>
    /// Reads the roots the chain may lead to. The chain policy replaces the system store,
    /// from <c>--cacert</c> or the OpenSSL build's <see cref="DefaultCaBundleFile" />, with the <c>--capath</c> roots; without
    /// any of them the chain is verified against the system store, and the chain policy is the
    /// Schannel build's revocation check (online, every certificate but the root, ADR-0930),
    /// or <see langword="null" /> under <c>--ssl-no-revoke</c> and in the OpenSSL build. With
    /// <c>--cacert</c> the Schannel build checks revocation below the root unless
    /// <see cref="TlsClientOptions.SkipRevocationCheck" /> is set, so a private CA with no
    /// revocation endpoint fails with exit 60 as in curl (ADR-0321); the OpenSSL build never
    /// checks it. The OpenSSL build then loads the <c>--crlfile</c> lists, as curl loads them
    /// after the <c>--cacert</c> file (BL-609), and has them look up the <c>--capath</c>
    /// directories' <c>&lt;hash&gt;.r&lt;n&gt;</c> lists too (ADR-1484). Beside a CA file and without <c>--capath</c>
    /// it reads <see cref="DefaultCaCertificateDirectory" /> as it would a <c>--capath</c> (ADR-1866); the Schannel build ignores <c>--crlfile</c>.
    /// Under <c>-k</c> no trust anchor is read, and either build gets the policy that disables certificate downloads.
    /// </summary>
    /// <returns>
    /// The chain policy, or <see langword="null" />, the roots trusted beside the system store, and
    /// the <c>--crlfile</c> lists, or <see langword="null" /> when none are checked.
    /// </returns>
    /// <exception cref="IOException">The <c>--cacert</c> file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The <c>--cacert</c> file cannot be opened.</exception>
    /// <exception cref="CryptographicException">
    /// Either build refuses the <c>--cacert</c> file's contents (the Schannel build as
    /// <see cref="SchannelCaCertificateFileException" />), or, as
    /// <see cref="CertificateRevocationListFileException" />, the <c>--crlfile</c>.
    /// </exception>
    internal (X509ChainPolicy? ChainPolicy, X509Certificate2Collection AnchorsBesideSystemStore, CertificateRevocationListFile? RevocationLists) ReadTrustAnchors()
    {
        if (options.Insecure)
        {
            // Neither build fetches a certificate or a revocation list under -k: curl builds no chain there, and Windows
            // would fetch one on this thread, about 15 seconds that no time limit can end (BL-5450, BL-7213).
            return (ChainPolicyWithoutDownloads(), [], null);
        }

        var (chainPolicy, anchorsBesideSystemStore) = ReadChainAnchors();
        return (chainPolicy, anchorsBesideSystemStore, ReadRevocationLists());
    }

    /// <summary>
    /// The build's exit code and message for trust anchors <see cref="ReadTrustAnchors" /> could
    /// not read: exit 82 for the <c>--crlfile</c>, exit 77 for the <c>--cacert</c> file, with the Schannel build's
    /// refusal of its contents as <see cref="SchannelCaCertificateFileException" /> carries it.
    /// </summary>
    /// <param name="exception">What <see cref="ReadTrustAnchors" /> threw.</param>
    /// <returns>The exit code and the message curl prints.</returns>
    internal (CurlExitCode ExitCode, string Message) TrustAnchorsUnusable(Exception exception) =>
        exception switch
        {
            CertificateRevocationListFileException => (CurlExitCode.SslCrlBadfile, TlsFailureMessages.OpenSslRevocationListFileUnusable(options.CertificateRevocationListFile!)),
            SchannelCaCertificateFileException refusal => (CurlExitCode.SslCacertBadfile, refusal.Message),
            _ => (CurlExitCode.SslCacertBadfile, CaCertificateFileUnusable()),
        };

    /// <summary>
    /// Verifies a chain apart from any handshake (ADR-1052): reads the trust anchors as a
    /// handshake does and judges the chain with the <see cref="HandBuiltCertificateVerifier" />
    /// the hand-built client hands its chain to, so <c>-k</c>, <c>--cacert</c>, <c>--capath</c>,
    /// <c>--crlfile</c>, <c>--pinnedpubkey</c>, exit 60 and every message are the handshake's.
    /// </summary>
    /// <param name="certificates">The DER certificates the server sent, its own first.</param>
    /// <param name="targetHost">The host the certificate is checked against.</param>
    /// <returns>The verdict, with the exit code and message a handshake would fail with.</returns>
    internal ServerCertificateChainVerdict VerifyChain(IReadOnlyList<ReadOnlyMemory<byte>> certificates, string targetHost)
    {
        ArgumentNullException.ThrowIfNull(certificates);
        ArgumentNullException.ThrowIfNull(targetHost);
        try
        {
            var (chainPolicy, anchorsBesideSystemStore, revocationLists) = ReadTrustAnchors();
            var verdict = new HandBuiltCertificateVerifier(this, chainPolicy, anchorsBesideSystemStore, revocationLists, targetHost)
                .Verify(new ServerCertificateChain([.. certificates.Select(der => der.ToArray())], targetHost, null));
            return verdict.IsAccepted ? ServerCertificateChainVerdict.Accepted : Rejection(((CurlExitCode, string))verdict.Rejection!);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CryptographicException)
        {
            return Rejection(TrustAnchorsUnusable(exception));
        }
    }

    /// <summary>
    /// Judges the OCSP response stapled to a chain <see cref="VerifyChain" /> accepted, as <c>--http3</c> judges it under
    /// <c>--cert-status</c> (ADR-1795, ADR-2061): the chain is verified again, because the issuer is looked for in the verified chain,
    /// which a server need not send whole.
    /// </summary>
    /// <param name="certificates">The DER certificates the server sent, its own first.</param>
    /// <param name="targetHost">The host the certificate was checked against.</param>
    /// <param name="ocspResponse">The DER response, or <see langword="null" /> when the server stapled none.</param>
    /// <returns>curl's message for the refusal, or <see langword="null" /> when the response vouches for the certificate.</returns>
    internal string? RefusalOfStapledStatus(IReadOnlyList<byte[]> certificates, string targetHost, byte[]? ocspResponse)
    {
        var (chainPolicy, anchorsBesideSystemStore, revocationLists) = ReadTrustAnchors();
        var verifier = new HandBuiltCertificateVerifier(this, chainPolicy, anchorsBesideSystemStore, revocationLists, targetHost);
        verifier.Verify(new ServerCertificateChain(certificates, targetHost, ocspResponse));
        var outcome = StapledCertificateStatus.Check(verifier, options.Insecure, timeProvider.GetUtcNow());
        return outcome.IsGood ? null : CertificateStatusFailureMessages.For(outcome);
    }

    private static ServerCertificateChainVerdict Rejection((CurlExitCode ExitCode, string Message) failure) =>
        ServerCertificateChainVerdict.Rejected(failure.ExitCode, failure.Message);

    private CertificateRevocationListFile? ReadRevocationLists() =>
        matchesSchannelBuild || options.CertificateRevocationListFile is null
            ? null
            : CertificateRevocationListFile.Load(options.CertificateRevocationListFile).LookingAlsoIn(CaCertificateDirectories());

    private (X509ChainPolicy? ChainPolicy, X509Certificate2Collection AnchorsBesideSystemStore) ReadChainAnchors()
    {
        if (!HasCaCertificates)
        {
            var besideSystemStore = TrustsOwnRootsBesideTheWindowsStores ? ReadCaFileAndDirectoryOrNeither() : ReadCaCertificateDirectory();
            rejectedCaCertificates = besideSystemStore.RejectedForServerAuthentication;
            return (SystemStoreChainPolicy(), besideSystemStore.Certificates);
        }

        var chainPolicy = new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            RevocationMode = matchesSchannelBuild && !options.SkipRevocationCheck
                ? X509RevocationMode.Online
                : X509RevocationMode.NoCheck,
            DisableCertificateDownloads = !matchesSchannelBuild,
        };
        chainPolicy.ApplicationPolicy.Add(ServerAuthentication);
        chainPolicy.CustomTrustStore.AddRange(ReadCaCertificates(ReadCaCertificateDirectory()));
        return (chainPolicy, []);
    }

    // The Schannel build checks the system store chain for revocation as Schannel's default
    // flags do: online, CRL distribution points and OCSP, every certificate but the root,
    // unless --ssl-no-revoke (ADR-0930). The OpenSSL build checks none: SslStream's default.
    // The OpenSSL build follows no AIA link, so a server that omits its intermediate is
    // refused with exit 60 as OpenSSL curl does (ADR-1296). Beside the roots given to a QUIC connect the
    // Windows stores keep the Schannel build's check: whether curl checks there was not measured (ADR-1867).
    private X509ChainPolicy? SystemStoreChainPolicy()
    {
        if (!matchesSchannelBuild && (!TrustsOwnRootsBesideTheWindowsStores || options.SkipRevocationCheck))
        {
            return ChainPolicyWithoutDownloads();
        }

        if (options.SkipRevocationCheck)
        {
            return null;
        }

        var chainPolicy = new X509ChainPolicy
        {
            RevocationMode = X509RevocationMode.Online,
            RevocationFlag = X509RevocationFlag.ExcludeRoot,
            DisableCertificateDownloads = !matchesSchannelBuild,
        };
        chainPolicy.ApplicationPolicy.Add(ServerAuthentication);
        return chainPolicy;
    }

    private static X509ChainPolicy ChainPolicyWithoutDownloads()
    {
        var chainPolicy = new X509ChainPolicy
        {
            RevocationMode = X509RevocationMode.NoCheck,
            DisableCertificateDownloads = true,
        };
        chainPolicy.ApplicationPolicy.Add(ServerAuthentication);
        return chainPolicy;
    }

    // The build's message for exit 77: the --cacert file cannot be used.
    private string CaCertificateFileUnusable() => matchesSchannelBuild
        ? TlsFailureMessages.SchannelCaCertificateFileUnusable(CaCertificateFile!)
        : TlsFailureMessages.OpenSslCaCertificateFileUnusable(CaCertificateFile!);

    /// <summary>
    /// Judges a certificate the server presented: what the handshake event reports about it,
    /// and whether it is accepted. A certificate <see cref="VerifyPeer" /> accepts, or any
    /// under <c>-k</c>, is then checked against <see cref="TlsClientOptions.PinnedPublicKey" />:
    /// a key the pin does not name is exit 90, so a certificate that fails both is exit 60, as
    /// curl reports it (ADR-0193, BL-608). The Schannel build with <c>--cacert</c> is the
    /// exception: it judges the pin first, so a certificate that fails both is exit 90
    /// (ADR-0504, BL-2270). Before the pin, a certificate
    /// <see cref="VerifyPeer" /> accepts is checked against the <c>--crlfile</c> lists, when
    /// there are any: a refusal is exit 60 with OpenSSL's verify result (ADR-0197, BL-609). The OpenSSL
    /// build also refuses a key or signature below <see cref="SecurityLevel" />, exit 60 (ADR-1684, BL-6975).
    /// </summary>
    /// <param name="errors">What was found wrong with the chain, as <see cref="SslStream" /> reports it.</param>
    /// <param name="chain">The chain built, if a certificate was presented.</param>
    /// <param name="targetHost">The host the certificate is checked against.</param>
    /// <param name="anchorsBesideSystemStore">The <c>--capath</c> roots trusted beside the system store.</param>
    /// <param name="revocationLists">The <c>--crlfile</c> lists <see cref="ReadTrustAnchors" /> read, or <see langword="null" />.</param>
    /// <param name="peerCertificates">The DER of what the server sent, its own certificate first.</param>
    /// <param name="stapledResponse">The OCSP response the server stapled, or <see langword="null" /> for none: the Schannel build lets a good or revoked one answer for the server's certificate.</param>
    /// <returns>The observation for the handshake event and the failure, or <see langword="null" /> to accept.</returns>
    internal (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) Judge(
        SslPolicyErrors errors,
        X509Chain? chain,
        string targetHost,
        X509Certificate2Collection anchorsBesideSystemStore,
        CertificateRevocationListFile? revocationLists,
        ReadOnlyMemory<byte>[] peerCertificates,
        byte[]? stapledResponse = null) =>
        WithSecurityLevelRefusal(
            JudgeAtAnySecurityLevel(errors, chain, targetHost, anchorsBesideSystemStore, revocationLists, peerCertificates, stapledResponse),
            chain,
            anchorsBesideSystemStore,
            peerCertificates);

    // Every check but OpenSSL's security level.
    private (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) JudgeAtAnySecurityLevel(
        SslPolicyErrors errors,
        X509Chain? chain,
        string targetHost,
        X509Certificate2Collection anchorsBesideSystemStore,
        CertificateRevocationListFile? revocationLists,
        ReadOnlyMemory<byte>[] peerCertificates,
        byte[]? stapledResponse)
    {
        if (RelyingOnAnUnsentIntermediate(chain, anchorsBesideSystemStore, peerCertificates))
        {
            return (
                new PeerVerification(false, OpenSslVerifyResult.UnableToGetIssuerCertificateLocally, peerCertificates),
                (CurlExitCode.PeerFailedVerification, UnableToGetLocalIssuerRefusal));
        }
        var stapled = StapledRevocationStatus(stapledResponse, chain, peerCertificates);
        RememberStapleOf(chain, stapled);
        errors = WithoutUnavailableRevocationAGoodStapleAnswers(errors, chain, stapled);
        var anchoredErrors = WithTheNameCheckCurlRuns(
            WithoutChainErrorsCurlTolerates(errors, chain, anchorsBesideSystemStore), chain, targetHost);
        using var reasonChain = ReasonChainFromAnchors(anchoredErrors, chain, anchorsBesideSystemStore);
        var observed = ObservePeerVerification(anchoredErrors, reasonChain ?? chain, chain, peerCertificates) with
        {
            RevocationCheckIncomplete = RevocationCheckIncomplete(chain, stapled),
            HostNameMismatched = RefusesTheName(anchoredErrors) && anchoredErrors == SslPolicyErrors.RemoteCertificateNameMismatch,
        };
        (observed, var refusal) = Refusal(observed, anchoredErrors, chain, targetHost, revocationLists, stapled, anchorsBesideSystemStore, reasonChain);
        var (judged, failure) = WithPinnedPublicKey(observed, refusal, peerCertificates);
        return WithSignatureFailureAsConnectError(judged, failure is { } refused ? AsRefusedInHandshake(refused) : null, reasonChain ?? chain);
    }

    /// <summary>
    /// Gets a value indicating whether the handshake judged runs over QUIC, where a wrong signature keeps its verify
    /// result: curl's connect error for it was measured over TCP only (BL-7223, ADR-1817).
    /// </summary>
    internal bool IsOverQuic { get; init; }

    private const string SignatureFailureRefusal = OpenSslHandshakeVerifyFailurePrefix + "certificate signature failure";

    // curl 8.24.0 on OpenSSL 4.1.1 reports a wrong signature as the handshake's own error, exit 35 with verify result 1,
    // not as the verify result's exit 60 (BL-7223, ADR-1817). Only a chain that was built can have been refused for one.
    private (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) WithSignatureFailureAsConnectError(
        PeerVerification observed,
        (CurlExitCode ExitCode, string Message)? failure,
        X509Chain? chain)
    {
        if (IsOverQuic || failure?.Message != SignatureFailureRefusal)
        {
            return (observed, failure);
        }

        return (observed with { VerifyResult = OpenSslVerifyResult.Unspecified }, (CurlExitCode.SslConnectError, OpenSslSignatureFailure.MessageOf(chain!)));
    }

    private const string OpenSslVerifyResultRefusalPrefix = "SSL certificate OpenSSL verify result: ";

    private const string OpenSslHandshakeVerifyFailurePrefix = "SSL certificate problem: ";

    /// <summary>
    /// Whether OpenSSL verifies the server's chain inside the handshake: curl 8.24.0's OpenSSL build sets
    /// <c>SSL_VERIFY_PEER</c> whenever it verifies the peer, so a chain that fails is refused when the server's
    /// Certificate message arrives, with an alert and before any client certificate is sent; curl 8.23.0 and
    /// 8.18.0 set <c>SSL_VERIFY_NONE</c> and judged the chain once the handshake was over (STD-471, BL-6880).
    /// The host name and the pinned public key are still curl's own checks, made after the handshake.
    /// </summary>
    internal bool VerifiesChainInHandshake => !matchesSchannelBuild && !options.Insecure;

    /// <summary>
    /// Whether the server's certificate is judged already when the server asks for a client certificate, as well as
    /// when the platform validates it: always but in the Schannel build under <c>-k</c>, which judges no certificate.
    /// </summary>
    internal bool JudgesCertificateOnClientCertificateRequest => !matchesSchannelBuild || !options.Insecure;

    /// <summary>
    /// Whether <paramref name="message" /> is the refusal of a chain OpenSSL verified inside the handshake:
    /// <c>SSL certificate problem: &lt;reason&gt;</c>, which <c>ossl_connect_step2</c> words from
    /// <c>SSL_get_verify_result</c> when <c>SSL_connect</c> fails with <c>certificate verify failed</c>, or a wrong
    /// signature's <see cref="OpenSslSignatureFailure">connect error</see>.
    /// </summary>
    /// <param name="message">A refusal's message.</param>
    /// <returns><see langword="true" /> for a refusal made inside the handshake.</returns>
    internal static bool IsRefusedInHandshake(string message) =>
        message.StartsWith(OpenSslHandshakeVerifyFailurePrefix, StringComparison.Ordinal) || OpenSslSignatureFailure.Is(message);

    /// <summary>
    /// Returns <paramref name="failed" /> carrying <paramref name="peerCertificates" /> when curl's OpenSSL build
    /// has listed them before the refusal it gives: a certificate for another name, a public key that is not
    /// pinned or an OCSP status <c>--cert-status</c> refuses, all judged once the handshake is over. A chain
    /// refused inside the handshake, and any other failure, lists none (measured with curl 8.24.0, STD-529,
    /// ADR-1713).
    /// </summary>
    /// <param name="failed">The failed handshake's result.</param>
    /// <param name="peerCertificates">The DER of what the server sent, its own certificate first.</param>
    /// <returns>The result, with the certificates or as it was.</returns>
    internal static ConnectResult ListingCertificatesRefusedAfterHandshake(ConnectResult failed, IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates) =>
        failed.ExitCode is CurlExitCode.PeerFailedVerification or CurlExitCode.SslPinnedPubKeyNotMatch or CurlExitCode.SslInvalidCertStatus
            && !IsRefusedInHandshake(failed.ErrorMessage!)
            ? failed.WithPeerCertificates(peerCertificates)
            : failed;

    // curl 8.24.0's OpenSSL build refuses a chain inside the handshake, so OpenSSL's verify result is worded
    // "SSL certificate problem: <reason>", without the code, in place of the "SSL certificate OpenSSL verify
    // result: <reason> (<code>)" curl 8.23.0 wrote once the handshake was over (measured with curl 8.24.0 on
    // OpenSSL 3.5.10 and 4.1.1, STD-471, BL-6880). A name or pin refusal keeps its own text.
    private (CurlExitCode ExitCode, string Message) AsRefusedInHandshake((CurlExitCode ExitCode, string Message) refusal) =>
        VerifiesChainInHandshake && refusal.Message.StartsWith(OpenSslVerifyResultRefusalPrefix, StringComparison.Ordinal)
            ? (refusal.ExitCode, OpenSslHandshakeVerifyFailurePrefix + WithoutVerifyResultCode(refusal.Message[OpenSslVerifyResultRefusalPrefix.Length..]))
            : refusal;

    // "unable to get local issuer certificate (20)" without its " (20)".
    private static string WithoutVerifyResultCode(string reason) =>
        reason[..reason.LastIndexOf(" (", StringComparison.Ordinal)];

    // The verdict once the verification refusal is known: the Schannel build with --cacert judges the
    // pinned public key first, so its failure wins; every other build judges it only for a certificate
    // verification accepted.
    private (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) WithPinnedPublicKey(
        PeerVerification observed,
        (CurlExitCode ExitCode, string Message)? refusal,
        ReadOnlyMemory<byte>[] peerCertificates)
    {
        if (JudgesPinnedPublicKeyBeforeVerification)
        {
            var pinned = JudgePinnedPublicKey(observed, peerCertificates);
            return (pinned.Observed, pinned.Failure ?? refusal);
        }

        return refusal is null ? JudgePinnedPublicKey(observed, peerCertificates) : (observed, refusal);
    }

    private const string UnableToGetLocalIssuerRefusal = "SSL certificate OpenSSL verify result: unable to get local issuer certificate (20)";

    // curl's OpenSSL build builds the chain from what the server sent and its trust anchors alone.
    // .NET's Unix X509Chain also reads, and saves AIA-downloaded certificates to, the CurrentUser CA
    // store (~/.dotnet/corefx/cryptography/x509stores/ca), so a chain whose middle certificate the
    // server did not send was completed from that store, which OpenSSL never reads: it fails
    // with "unable to get local issuer certificate (20)" (BL-5449, STD-131). The first
    // element is the server's own and the last the anchor, neither of which need be sent.
    // An element the --capath holds is a trust source OpenSSL reads too, so it needs no sending (STD-182).
    private bool RelyingOnAnIntermediateTheServerDidNotSend(X509Chain? chain, X509Certificate2Collection anchors, ReadOnlyMemory<byte>[] peerCertificates)
    {
        return !matchesSchannelBuild
            && !options.Insecure
            && chain is not null
            && peerCertificates.Length > 0
            && chain.ChainElements.Skip(1).Take(Math.Max(0, AnchorIndexOf(chain) - 1)).Any(element => !WasSent(element.Certificate, peerCertificates, anchors));
    }

    // Beside the Windows stores curl reads their CA store, so an intermediate from it needs no sending (ADR-1867).
    private bool RelyingOnAnUnsentIntermediate(X509Chain? chain, X509Certificate2Collection anchors, ReadOnlyMemory<byte>[] peerCertificates) =>
        !TrustsOwnRootsBesideTheWindowsStores
        && (RelyingOnAnIntermediateTheServerDidNotSend(chain, anchors, peerCertificates)
            || AnchoredChainRelyingOnAnIntermediateTheServerDidNotSend(chain, anchors, peerCertificates));

    // The same test for the chain rebuilt against the --capath roots, which the system store's
    // intermediates reach too when the SslStream chain does not end at an anchor (BL-5827).
    private bool AnchoredChainRelyingOnAnIntermediateTheServerDidNotSend(X509Chain? chain, X509Certificate2Collection anchors, ReadOnlyMemory<byte>[] peerCertificates)
    {
        if (matchesSchannelBuild || options.Insecure || peerCertificates.Length == 0)
        {
            return false;
        }

        using var rebuilt = RebuildAgainstAnchors(chain, anchors, requireServerAuthentication: true, out _);
        return rebuilt is not null
            && EndsAtAnchor(rebuilt, anchors)
            && rebuilt.ChainElements.Skip(1).Take(Math.Max(0, rebuilt.ChainElements.Count - 2)).Any(element => !WasSent(element.Certificate, peerCertificates, anchors));
    }

    private static bool WasSent(X509Certificate2 certificate, ReadOnlyMemory<byte>[] peerCertificates, X509Certificate2Collection anchors) =>
        peerCertificates.Any(sent => sent.Span.SequenceEqual(certificate.RawData))
        || anchors.Any(anchor => anchor.RawData.AsSpan().SequenceEqual(certificate.RawData));

    // The Schannel build checks revocation with CertGetCertificateChain on the context Schannel
    // attached the server's stapled OCSP response to, so a staple that says good or revoked
    // answers for the server's own certificate before any online check (CGR-014, ADR-0834).
    // A staple that says neither, or none, leaves the online check to decide; -k and
    // --ssl-no-revoke check nothing, and the OpenSSL build reads a staple only for --cert-status.
    private OcspStapleStatus? StapledRevocationStatus(byte[]? stapledResponse, X509Chain? chain, ReadOnlyMemory<byte>[] peerCertificates) =>
        !matchesSchannelBuild || options.Insecure || options.SkipRevocationCheck || stapledResponse is null || peerCertificates.Length == 0
            ? null
            : OcspStapleVerifier.VerifyForSchannelRevocationCheck(
                stapledResponse,
                IssuerCandidates(chain, peerCertificates),
                timeProvider.GetUtcNow(),
                (responder, responseCertificates) => ChainsOcspResponderToTrustAnchor(chain, responder, responseCertificates)).Status;

    private static readonly Oid OcspSigning = new("1.3.6.1.5.5.7.3.9");

    // CryptoAPI takes a staple signed by an id-kp-OCSPSigning responder the leaf's issuer did not sign, such as
    // one the --cacert root made, when the responder chains, through the certificates the response carries,
    // to what the connection trusts: the server chain's own trust mode and anchors (measured with curl 8.23.0,
    // STD-341, ADR-1559). The responder's own revocation is not asked about, as CryptoAPI did not ask.
    private bool ChainsOcspResponderToTrustAnchor(X509Chain? chain, byte[] responder, IReadOnlyList<byte[]> responseCertificates)
    {
        if (chain is null)
        {
            return false;
        }

        using var responderChain = new X509Chain();
        var policy = responderChain.ChainPolicy;
        policy.RevocationMode = X509RevocationMode.NoCheck;
        policy.VerificationTime = timeProvider.GetUtcNow().UtcDateTime;
        policy.ApplicationPolicy.Add(OcspSigning);
        policy.TrustMode = chain.ChainPolicy.TrustMode;
        policy.CustomTrustStore.AddRange(chain.ChainPolicy.CustomTrustStore);
        var carried = new X509Certificate2Collection();
        try
        {
            foreach (var der in responseCertificates)
            {
                carried.Add(X509CertificateLoader.LoadCertificate(der));
            }

            policy.ExtraStore.AddRange(carried);
            using var certificate = X509CertificateLoader.LoadCertificate(responder);
            return responderChain.Build(certificate);
        }
        catch (CryptographicException)
        {
            return false;
        }
        finally
        {
            foreach (var loaded in carried)
            {
                loaded.Dispose();
            }
        }
    }

    // What the server sent, its own certificate first, then the chain built, which holds the
    // --cacert root a server that sends only its own certificate leaves out: the staple's issuer.
    private static byte[][] IssuerCandidates(X509Chain? chain, ReadOnlyMemory<byte>[] peerCertificates) =>
        [.. peerCertificates.Select(der => der.ToArray()), .. (chain?.ChainElements.Select(element => element.Certificate.RawData) ?? [])];

    // --ssl-revoke-best-effort let a revocation status no staple answered go unchecked.
    private bool RevocationCheckIncomplete(X509Chain? chain, OcspStapleStatus? stapled) =>
        !options.Insecure && !AGoodStapleAnswersTheChain(chain, stapled) && RevocationBestEffortTolerates(chain);

    private const long UnsuitablePurposeVerifyResult = 26;

    private static PeerVerification WithRefusalVerifyResult(PeerVerification observed, string refusalMessage) =>
        refusalMessage switch
        {
            OpenSslUnsuitablePurposeRefusal => observed with { VerifyResult = UnsuitablePurposeVerifyResult },
            OpenSslCertificateRejectedRefusal => observed with { VerifyResult = CertificateRejectedVerifyResult },
            _ => observed,
        };

    private const string OpenSslUnsuitablePurposeRefusal = "SSL certificate OpenSSL verify result: unsuitable certificate purpose (26)";

    // OpenSSL's server purpose check, run against the --capath roots: a certificate whose extended key usage forbids server authentication fails (BL-5310).
    private (CurlExitCode ExitCode, string Message)? PurposeRefusal(SslPolicyErrors errors, X509Chain? chain, X509Certificate2Collection anchors) =>
        options.Insecure || matchesSchannelBuild || errors.HasFlag(SslPolicyErrors.RemoteCertificateNameMismatch) || !AnchorsRefuseServerPurpose(chain, anchors)
            ? null
            : (CurlExitCode.PeerFailedVerification, OpenSslUnsuitablePurposeRefusal);

    // The first refusal: a rejected --cacert or --capath certificate unless the name is refused too, a revoked staple, the chain or name, then a --crlfile list,
    // which goes before a chain's signature, dates and name constraints and before the name (ADR-1997). A list's
    // refusal is OpenSSL's verify result too, so %{ssl_verify_result} reports its code, 23 for
    // a revoked certificate and 12 for an expired list (measured with curl 8.18.0, CGR-168).
    private (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) Refusal(
        PeerVerification observed,
        SslPolicyErrors anchoredErrors,
        X509Chain? chain,
        string targetHost,
        CertificateRevocationListFile? revocationLists,
        OcspStapleStatus? stapled,
        X509Certificate2Collection anchorsBesideSystemStore,
        X509Chain? reasonChain)
    {
        var purposeRefusal = PurposeRefusal(anchoredErrors, chain, anchorsBesideSystemStore);
        if ((RejectedCaCertificateOrRevokedStapleRefusal(anchoredErrors, chain, stapled, anchorsBesideSystemStore) ?? purposeRefusal) is { } first)
        {
            return (WithRefusalVerifyResult(observed, first.Message), first);
        }

        return RefusalOfPeerOrRevocationLists(observed, anchoredErrors, chain, targetHost, revocationLists, anchorsBesideSystemStore, reasonChain);
    }

    private (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) RefusalOfPeerOrRevocationLists(
        PeerVerification observed,
        SslPolicyErrors anchoredErrors,
        X509Chain? chain,
        string targetHost,
        CertificateRevocationListFile? revocationLists,
        X509Certificate2Collection anchorsBesideSystemStore,
        X509Chain? reasonChain)
    {
        var refusal = VerifyPeer(anchoredErrors, chain, targetHost, [], reasonChain);
        if (refusal is null || ReadsRevocationListsBefore(refusal.Value.Message, anchoredErrors, reasonChain ?? chain))
        {
            var verdict = StoreRootOrRevocationListVerdict(observed, chain, anchorsBesideSystemStore, revocationLists);

            if (refusal is null || verdict.Failure is not null)
            {
                return verdict;
            }
        }

        return (WithRefusalVerifyResult(observed, refusal.Value.Message), refusal);
    }

    // The verify results OpenSSL comes to after it has read the --crlfile lists; Ok is a chain curl refuses for the name alone.
    private static readonly long?[] VerifyResultsAfterRevocationLists =
    [
        OpenSslVerifyResult.Ok,
        OpenSslVerifyResult.Unspecified,
        OpenSslVerifyResult.CertificateSignatureFailure,
        OpenSslVerifyResult.CertificateNotYetValid,
        OpenSslVerifyResult.CertificateHasExpired,
        OpenSslVerifyResult.PermittedSubtreeViolation,
        OpenSslVerifyResult.ExcludedSubtreeViolation,
        OpenSslVerifyResult.UnsupportedConstraintType,
        OpenSslVerifyResult.UnsupportedNameSyntax,
    ];

    // Whether OpenSSL reads the lists before it finds what refuses the chain. With lists it takes no partial chain either, so one
    // that ends at a listed intermediate fails for want of an issuer before anything else (measured with curl 8.24.0, STD-551).
    private bool ReadsRevocationListsBefore(string refusalMessage, SslPolicyErrors errors, X509Chain? chain) =>
        !matchesSchannelBuild
        && refusalMessage != OpenSslUnsuitablePurposeRefusal
        && chain is { ChainElements.Count: > 0 }
        && IsRefusedAfterRevocationLists(errors, chain);

    private bool IsRefusedAfterRevocationLists(SslPolicyErrors errors, X509Chain chain) =>
        EndsAtAListedIntermediate(chain)
        || VerifyResultsAfterRevocationLists.Contains(OpenSslVerifyResult.Of(errors & SslPolicyErrors.RemoteCertificateChainErrors, chain, timeProvider.GetUtcNow()));

    private static bool EndsAtAListedIntermediate(X509Chain chain) =>
        !IsSelfSigned(chain.ChainElements[^1].Certificate) && ListsAnAnchorCandidate(chain);

    // curl checks the name before OpenSSL's verify result, so a refused name outranks a
    // rejected --cacert or --capath certificate (curl 8.18.0 on OpenSSL 3.5.5, BL-5926).
    private (CurlExitCode ExitCode, string Message)? RejectedCaCertificateOrRevokedStapleRefusal(SslPolicyErrors anchoredErrors, X509Chain? chain, OcspStapleStatus? stapled, X509Certificate2Collection anchorsBesideSystemStore) =>
        (RefusesTheName(anchoredErrors) ? null : RejectedCaCertificateRefusal(chain, anchorsBesideSystemStore)) ?? RevokedStapleRefusal(stapled);

    // The system store's chain stops short of a --capath root the server did not send, so a chain
    // not ending at a self-signed certificate is checked against the lists as rebuilt against the
    // --capath certificates, the chain OpenSSL builds (STD-219).
    private (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) RevocationListVerdict(
        PeerVerification observed,
        X509Chain? chain,
        X509Certificate2Collection anchorsBesideSystemStore,
        CertificateRevocationListFile? revocationLists)
    {
        if (revocationLists is null)
        {
            return (observed, null);
        }

        using var anchored = IsSelfSigned(chain!.ChainElements[^1].Certificate)
            ? null
            : RebuildAgainstAnchors(chain, anchorsBesideSystemStore, requireServerAuthentication: true, out _);
        return revocationLists.FirstRefusal(anchored ?? chain, timeProvider.GetUtcNow()) is { } verifyResult
            ? (observed with { VerifyResult = verifyResult }, (CurlExitCode.PeerFailedVerification, TlsFailureMessages.OpenSslRevocationListRefusal(verifyResult)))
            : (observed, null);
    }

    // A good staple answers the revocation status the online check could not fetch, and overrules a
    // CRL that lists the server's own certificate: CryptoAPI reads the staple Schannel attached before
    // any list, so curl 8.23.0's Schannel build accepts such a certificate, --ssl-revoke-best-effort or
    // not and through an HTTPS proxy too (measured, STD-341, ADR-1559).
    private SslPolicyErrors WithoutUnavailableRevocationAGoodStapleAnswers(SslPolicyErrors errors, X509Chain? chain, OcspStapleStatus? stapled) =>
        AGoodStapleAnswersTheChain(chain, stapled) && HasOnlyRevocationStatusAGoodStapleAnswers(ReadChainStatus(chain))
            ? errors & ~SslPolicyErrors.RemoteCertificateChainErrors
            : errors;

    // Every fault is a revocation status: unknown, offline or revoked. AGoodStapleAnswersTheChain has
    // already found that no intermediate below the anchor carries one, so they are the server's own.
    private static bool HasOnlyRevocationStatusAGoodStapleAnswers(X509ChainStatus[] chainStatus) =>
        chainStatus.Length > 0
        && chainStatus.All(status => (status.Status & ~(UnavailableRevocationFlags | X509ChainStatusFlags.Revoked)) == 0);

    // A staple answers for the server's own certificate alone, so a good one settles the chain's
    // revocation only while no intermediate below the anchor has a status the online check could
    // not fetch, or is revoked: curl 8.23.0's Schannel build still fails such a chain "the revocation status is
    // unknown", exit 60, staple or not (measured, STD-300, BL-6432).
    private bool AGoodStapleAnswersTheChain(X509Chain? chain, OcspStapleStatus? stapled) =>
        stapled == OcspStapleStatus.Good
        && (chain is null || ReadIntermediatesBelowAnchorStatus(chain).All(status => (status.Status & (UnavailableRevocationFlags | X509ChainStatusFlags.Revoked)) == 0));

    // A revoked staple fails as a revoked chain does, --ssl-revoke-best-effort or not (measured
    // with curl 8.21.0, BL-3826): exit 60 with --cacert, which curl's Schannel build checks
    // after the handshake, else the handshake's own CRYPT_E_REVOKED, exit 35.
    private (CurlExitCode ExitCode, string Message)? RevokedStapleRefusal(OcspStapleStatus? stapled) =>
        stapled != OcspStapleStatus.Revoked
            ? null
            : HasCaCertificates
                ? (CurlExitCode.PeerFailedVerification, TlsFailureMessages.SchannelChainRevoked)
                : (CurlExitCode.SslConnectError, SchannelCertificateRevoked);

    // With --cacert curl's Schannel build validates the chain itself after the handshake, and
    // checks the pin before that, so a wrong pin is exit 90 even where the chain would fail
    // (measured with curl 8.21.0, BL-2270; upstream test2035, test2038, test2042). Without
    // --cacert Schannel validates inside the handshake, before the pin.
    private bool JudgesPinnedPublicKeyBeforeVerification =>
        matchesSchannelBuild && HasCaCertificates;

    /// <summary>
    /// Whether the server certificate is judged only once the handshake is over. With
    /// <c>--cacert</c> (<c>--proxy-cacert</c> for an HTTPS proxy) curl's Schannel build validates
    /// the chain itself after the handshake, so a server that ends it with an alert, such as
    /// one that requires a client certificate, ends it exit 35 whatever its certificate (measured
    /// with curl 8.23.0: an untrusted chain, an unknown revocation status; STD-250, BL-6385).
    /// Without <c>--cacert</c> Schannel validates inside the handshake, before the client
    /// certificate is asked for, and that verdict stands (STD-174, BL-5822).
    /// </summary>
    internal bool JudgesCertificateAfterHandshake => matchesSchannelBuild && HasCaCertificates;

    // The pin is checked only once the certificate is accepted, and only then does curl print
    // the " public key hash:" line (ADR-0336, BL-877).
    private (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) JudgePinnedPublicKey(
        PeerVerification observed,
        ReadOnlyMemory<byte>[] peerCertificates)
    {
        var refusal = PinnedPublicKey.Refusal(options.PinnedPublicKey, peerCertificates);
        return (
            observed with
            {
                PinnedPublicKeyHash = PinnedPublicKey.ReportedHash(options.PinnedPublicKey, peerCertificates),
                PinnedPublicKeyRefused = refusal is not null,
            },
            refusal);
    }

    // Reached only for a chain VerifyPeer accepted without -k, so a chain was built.
    /// <summary>
    /// Decides whether the server certificate is accepted, and if not, what curl says.
    /// </summary>
    /// <param name="errors">What <see cref="SslStream" /> found wrong.</param>
    /// <param name="chain">The chain it built, if a certificate was presented.</param>
    /// <param name="targetHost">The host the certificate was checked against.</param>
    /// <param name="anchorsBesideSystemStore">
    /// Roots trusted in addition to the system store, from <c>--capath</c> without
    /// <c>--cacert</c>.
    /// </param>
    /// <param name="reasonChain">The chain rebuilt against <paramref name="anchorsBesideSystemStore" />, whose statuses name the reason, or <see langword="null" /> to name it from <paramref name="chain" />.</param>
    /// <returns>
    /// <see langword="null" /> to accept the certificate, otherwise the exit code and message:
    /// exit 60, except in the Schannel build without <c>--cacert</c>, where a certificate
    /// that is only out of date fails the handshake itself, exit 35.
    /// </returns>
    internal (CurlExitCode ExitCode, string Message)? VerifyPeer(
        SslPolicyErrors errors,
        X509Chain? chain,
        string targetHost,
        X509Certificate2Collection anchorsBesideSystemStore,
        X509Chain? reasonChain = null)
    {
        if (options.Insecure && !options.ChecksHostNameWhenInsecure)
        {
            return null;
        }

        errors = WithTheNameCheckCurlRuns(
            WithoutChainErrorsCurlTolerates(errors, chain, anchorsBesideSystemStore), chain, targetHost);
        if (PurposeRefusal(errors, chain, anchorsBesideSystemStore) is { } purposeRefusal)
        {
            return purposeRefusal;
        }

        return RefusalOfRemainingErrors(errors, chain, targetHost, reasonChain);
    }

    private (CurlExitCode ExitCode, string Message)? RefusalOfRemainingErrors(SslPolicyErrors errors, X509Chain? chain, string targetHost, X509Chain? reasonChain)
    {
        if (options.Insecure)
        {
            // CURLOPT_SSL_VERIFYHOST without CURLOPT_SSL_VERIFYPEER: only the name counts.
            errors &= SslPolicyErrors.RemoteCertificateNameMismatch;
        }

        if (errors == SslPolicyErrors.None)
        {
            return null;
        }

        return matchesSchannelBuild
            ? SchannelRefusal(errors, chain, targetHost)
            : (CurlExitCode.PeerFailedVerification, TlsFailureMessages.OpenSslPeerFailedVerification(errors, reasonChain ?? chain, targetHost));
    }

    // Taken while the chain is alive, whether or not -k lets the handshake go on, because
    // SslStream disposes the chain once its callback returns.
    private PeerVerification ObservePeerVerification(
        SslPolicyErrors anchoredErrors,
        X509Chain? reasonChain,
        X509Chain? chain,
        ReadOnlyMemory<byte>[] peerCertificates)
    {
        var reportedChain = chain is { ChainElements.Count: > 0 }
            && (anchoredErrors & SslPolicyErrors.RemoteCertificateChainErrors) == 0
                ? ListChainElements(chain)
                : peerCertificates;
        return new PeerVerification(
            anchoredErrors == SslPolicyErrors.None,
            RefusesTheName(anchoredErrors)
                ? OpenSslVerifyResult.Unspecified
                : OpenSslVerifyResult.Of(anchoredErrors, reasonChain, timeProvider.GetUtcNow()),
            reportedChain);
    }

    // curl checks the name before the chain and, when the name fails, reports
    // X509_V_ERR_UNSPECIFIED whatever the chain's code; -k checks no name (BL-661).
    private bool RefusesTheName(SslPolicyErrors anchoredErrors) =>
        !options.Insecure && (anchoredErrors & SslPolicyErrors.RemoteCertificateNameMismatch) != 0;

    private static ReadOnlyMemory<byte>[] ListChainElements(X509Chain chain)
    {
        var elements = new List<ReadOnlyMemory<byte>>();
        foreach (var element in chain.ChainElements)
        {
            elements.Add(element.Certificate.RawData);
        }

        return [.. elements];
    }
}

