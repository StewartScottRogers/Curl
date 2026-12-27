using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// The hand-built client's <see cref="IServerCertificateVerifier" /> (ADR-0140, "The
/// verification hand-off"): builds the <see cref="X509Chain" /> <see cref="SslStream" />
/// would build for what the server sent, computes the <see cref="SslPolicyErrors" /> it would
/// pass to its validation callback, and hands both to the same
/// <see cref="ServerCertificateVerification" /> <see cref="SslStreamTlsProvider" /> uses. So
/// <c>-k</c>, <c>--cacert</c>, <c>--capath</c>, exit 60 and every message are the same on
/// both paths.
/// </summary>
/// <param name="verification">The shared judgement.</param>
/// <param name="chainPolicy">The <c>--cacert</c> chain policy; in the Schannel build without <c>--ssl-no-revoke</c> the system store's online-revocation policy (<c>ServerCertificateVerification.SystemStoreChainPolicy</c>); or <see langword="null" /> for the system store with no revocation check.</param>
/// <param name="anchorsBesideSystemStore">The <c>--capath</c> roots trusted beside the system store.</param>
/// <param name="revocationLists">The <c>--crlfile</c> lists, or <see langword="null" /> when none are checked.</param>
/// <param name="targetHost">The host the certificate is checked against, IPv6 brackets and all.</param>
/// <param name="untrustedStapleClock">
/// Under <c>-k</c> with <c>--cert-status</c>, the clock the stapled OCSP response is read at;
/// <see langword="null" /> otherwise. curl's OpenSSL build loads no trust store under <c>-k</c>,
/// so <c>OCSP_basic_verify</c> trusts no responder and every staple that reads as a successful
/// response is refused with exit 91 <c>OCSP response verification failed</c> (ADR-0862, CGR-167).
/// </param>
internal sealed class HandBuiltCertificateVerifier(
    ServerCertificateVerification verification,
    X509ChainPolicy? chainPolicy,
    X509Certificate2Collection anchorsBesideSystemStore,
    CertificateRevocationListFile? revocationLists,
    string targetHost,
    TimeProvider? untrustedStapleClock = null) : IServerCertificateVerifier
{
    // What SslStream asks of a server certificate's chain: the server authentication usage.
    private static readonly Oid ServerAuthentication = new("1.3.6.1.5.5.7.3.1");

    /// <summary>
    /// Gets the step that builds the server certificate's chain, the chain's own build by default; a
    /// test replaces it to stand in for .NET on Linux throwing for OpenSSL's error 1 (ADR-1446, BL-6062).
    /// </summary>
    internal Func<X509Chain, X509Certificate2, bool> ChainBuildStep { get; init; } = static (chain, certificate) => chain.Build(certificate);

    /// <summary>
    /// Gets the verifier's setting that holds a rejection back until the handshake is over, as curl's Schannel build with <c>--cacert</c> does:
    /// the server certificate is accepted by the handshake and the rejection is left in <see cref="DeferredRejection" />, so a server that ends the
    /// handshake with an alert is exit 35 whatever its certificate (STD-250, BL-6385). The OpenSSL build sets it for its host name
    /// and pin refusals; a chain refusal worded <c>SSL certificate problem:</c> is refused at once all the same (STD-471, BL-6880).
    /// </summary>
    internal bool DefersRejectionUntilHandshakeEnds { get; init; }

    /// <summary>
    /// Gets the verifier's setting that refuses, in the handshake and before any chain is judged, a server that sent a certificate
    /// signed over MD5, MD4 or MD2, as curl's Schannel build does with exit 35 whatever <c>-k</c>, <c>--cacert</c> or the revocation
    /// options say (<see cref="SchannelBrokenDigestSignature" />; STD-326, BL-6479).
    /// </summary>
    internal bool RefusesBrokenDigestSignatures { get; init; }

    /// <summary>
    /// Gets whether <see cref="Verify" /> refused the chain for a broken-digest signature, which the Schannel build does in
    /// <c>InitializeSecurityContext</c> before it loads the <c>--cacert</c> file (STD-410, BL-6640).
    /// </summary>
    internal bool BrokenDigestSignatureRefused { get; private set; }

    /// <summary>
    /// Gets whether <see cref="Verify" /> refused the chain inside the handshake as curl 8.24.0's OpenSSL build does,
    /// so nothing the handshake negotiated is reported (STD-471, BL-6880).
    /// </summary>
    internal bool RefusedInHandshake => AlertRefusingChainInHandshake is not null;

    /// <summary>
    /// Gets the alert <see cref="Verify" /> refused the chain with inside the handshake, or <see langword="null" /> when it
    /// did not (STD-471, BL-6880).
    /// </summary>
    internal TlsAlertDescription? AlertRefusingChainInHandshake { get; private set; }

    /// <summary>Gets the rejection held back by <see cref="DefersRejectionUntilHandshakeEnds" />, or <see langword="null" />.</summary>
    internal (CurlExitCode ExitCode, string Message)? DeferredRejection { get; private set; }

    /// <summary>Gets how many certificates the <c>--cacert</c> file added to the chain policy's trust store, none without one.</summary>
    internal int CaCertificateCount => chainPolicy?.CustomTrustStore.Count ?? 0;

    /// <summary>Gets what the handshake event reports about the certificate once it has been judged.</summary>
    public PeerVerification Observed { get; private set; } = PeerVerification.Unobserved;

    /// <summary>Gets the DER of every certificate the server sent, its own first, once it has been judged.</summary>
    public ReadOnlyMemory<byte>[] PeerCertificates { get; private set; } = [];

    /// <summary>
    /// Gets the chain as it was presented, with the version, suite and ALPN protocol the
    /// handshake had negotiated by then, or <see langword="null" /> before it is judged.
    /// </summary>
    public ServerCertificateChain? Presented { get; private set; }

    /// <inheritdoc />
    /// <remarks>
    /// A rejection carries the exit code and message as a <c>(CurlExitCode, string)</c> tuple,
    /// which <see cref="HandBuiltTlsProvider" /> reports as the handshake's failure.
    /// </remarks>
    public ServerCertificateVerdict Verify(ServerCertificateChain presented)
    {
        ArgumentNullException.ThrowIfNull(presented);

        Presented = presented;
        PeerCertificates = [.. presented.Certificates.Select(der => new ReadOnlyMemory<byte>(der))];
        var sent = LoadAll(presented.Certificates);
        try
        {
            BrokenDigestSignatureRefused = RefusesBrokenDigestSignatures && SchannelBrokenDigestSignature.RefusesAny(sent);
            return BrokenDigestSignatureRefused
                ? ServerCertificateVerdict.Rejected(SchannelBrokenDigestSignature.Rejection)
                : Judge(sent);
        }
        finally
        {
            foreach (var certificate in sent)
            {
                certificate.Dispose();
            }
        }
    }

    // Every certificate the server sent, or none when its own does not parse, as though it
    // sent nothing; the others are only chain candidates, so one that does not parse is left out.
    private static List<X509Certificate2> LoadAll(IReadOnlyList<byte[]> certificates)
    {
        var loaded = new List<X509Certificate2>();
        foreach (var der in certificates)
        {
            try
            {
                loaded.Add(X509CertificateLoader.LoadCertificate(der));
            }
            catch (CryptographicException) when (loaded.Count > 0)
            {
                // A chain candidate that does not parse cannot help build the chain.
            }
            catch (CryptographicException)
            {
                return [];
            }
        }

        return loaded;
    }

    private ServerCertificateVerdict Judge(List<X509Certificate2> sent)
    {
        using var chain = new X509Chain();
        var errors = sent.Count == 0
            ? SslPolicyErrors.RemoteCertificateNotAvailable
            : BuildChain(chain, sent);
        var (observed, failure) = verification.Judge(
            errors, sent.Count == 0 ? null : chain, targetHost, anchorsBesideSystemStore, revocationLists, PeerCertificates, Presented!.OcspResponse);
        Observed = observed;
        return failure is { } rejected
            ? RejectOrDefer(rejected)
            : RefusesUntrustedStaple()
            ? RefuseUntrustedStaple()
            : ServerCertificateVerdict.Accepted;
    }

    /// <summary>
    /// Gets the verifier's setting that holds the <c>-k</c> refusal of a staple no responder is trusted for back until the
    /// handshake is over, in <see cref="DeferredRejection" />, as curl's OpenSSL build checks the status after <c>SSL_connect</c>
    /// (STD-401, BL-6710).
    /// </summary>
    internal bool DefersStapleRefusal { get; init; }

    private ServerCertificateVerdict RefuseUntrustedStaple()
    {
        var refused = (CurlExitCode.SslInvalidCertStatus, CertificateStatusFailureMessages.For(new OcspStapleOutcome(OcspStapleStatus.SignatureInvalid)));
        if (DefersStapleRefusal)
        {
            DeferredRejection = refused;
            return ServerCertificateVerdict.Accepted;
        }

        return ServerCertificateVerdict.Rejected(refused, TlsAlertDescription.BadCertificateStatusResponse);
    }

    // A chain curl 8.24.0's OpenSSL build refuses inside the handshake is refused at once, with the alert OpenSSL
    // sends for its verify result, so no client certificate follows (STD-471, BL-6880); a held-back refusal waits.
    private ServerCertificateVerdict RejectOrDefer((CurlExitCode ExitCode, string Message) rejected)
    {
        if (ServerCertificateVerification.IsRefusedInHandshake(rejected.Message))
        {
            AlertRefusingChainInHandshake = OpenSslSignatureFailure.Is(rejected.Message)
                ? TlsAlertDescription.DecryptError
                : OpenSslVerifyAlert.Of(Observed.VerifyResult);
            return ServerCertificateVerdict.Rejected(rejected, AlertRefusingChainInHandshake.Value);
        }

        if (!DefersRejectionUntilHandshakeEnds)
        {
            return ServerCertificateVerdict.Rejected(rejected);
        }

        DeferredRejection = rejected;
        return ServerCertificateVerdict.Accepted;
    }

    // curl's verifystatus() refuses a missing, unreadable or unsuccessful response before
    // OCSP_basic_verify, which trusts no responder without a trust store, so only those
    // outcomes keep their own message under -k (measured with curl 8.18.0 on OpenSSL 3.5.5).
    private bool RefusesUntrustedStaple() =>
        untrustedStapleClock is not null
        && Presented!.Certificates.Count > 0
        && OcspStapleVerifier.Verify(Presented.OcspResponse, Presented.Certificates, untrustedStapleClock.GetUtcNow()).Status
            is not (OcspStapleStatus.NoResponse or OcspStapleStatus.Malformed or OcspStapleStatus.Unsuccessful);

    // The chain SslStream builds: the policy ServerCertificateVerification read (--cacert, or the
    // Schannel build's system store revocation check), or the system store for server
    // authentication, with what else the server sent as candidates; then its name check.
    private SslPolicyErrors BuildChain(X509Chain chain, List<X509Certificate2> sent)
    {
        if (chainPolicy is null)
        {
            chain.ChainPolicy.ApplicationPolicy.Add(ServerAuthentication);
            chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        }
        else
        {
            chain.ChainPolicy = chainPolicy.Clone();
        }

        chain.ChainPolicy.ExtraStore.AddRange(sent.Skip(1).ToArray());
        var errors = CertificateChainBuild.Build(chain, () => ChainBuildStep(chain, sent[0])) ? SslPolicyErrors.None : SslPolicyErrors.RemoteCertificateChainErrors;
        return MatchesAsCurlDoes(sent[0], SslStreamTlsProvider.VerifiedHostName(targetHost, insecure: false)!)
            ? errors
            : errors | SslPolicyErrors.RemoteCertificateNameMismatch;
    }

    // .NET lets "*.test" stand for "a.test"; curl needs two dots in a wildcard pattern, so a
    // certificate whose DNS names match only that way is refused (BL-5008). Since curl 8.24.0
    // the OpenSSL build never reads the common name, so a certificate with no subjectAltName of
    // the target's kind matches nothing (BL-6745).
    private static bool MatchesAsCurlDoes(X509Certificate2 certificate, string host)
    {
        if (OpenSslCommonNameRefusal.RefusesHostName(certificate, host))
        {
            return false;
        }

        if (System.Net.IPAddress.TryParse(host, out _))
        {
            return certificate.MatchesHostname(host);
        }

        var dnsNames = certificate.Extensions.OfType<X509SubjectAlternativeNameExtension>()
            .SelectMany(names => names.EnumerateDnsNames());
        return certificate.MatchesHostname(host) && dnsNames.Any(name => SchannelCommonNameCheck.PatternMatchesHost(name, host));
    }
}
