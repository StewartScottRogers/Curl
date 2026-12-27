using System.Collections.Frozen;

using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// Applies <c>--curves</c> and <c>--sigalgs</c> to the platform curl's ClientHello profile
/// for the hand-built client in the OpenSSL build (ADR-0151, ADR-0284): the groups, key shares
/// and signature schemes they name replace the profile's, and the rest of the ClientHello
/// stays the profile's. The Schannel build ignores both, whatever their value, as curl 8.22.0
/// Schannel does (measured, BL-3305, ADR-0874). Failures come in the OpenSSL build's order (measured, BL-709): a
/// refused <c>--curves</c> value, then a refused <c>--sigalgs</c> value (both exit 59), then
/// no group left, then no signature scheme left, then - when TLS 1.3 is offered - no key
/// share left (all three exit 35, BL-1082). Under a TLS 1.2 ceiling the one failure is no
/// scheme TLS 1.2 can check, with OpenSSL's <c>no ciphers available</c>; no group left is no
/// failure there, the ClientHello leaving the group extensions out (BL-1094). A group or scheme below the security level
/// <c>--ciphers</c> sets is not offered, whether an option names it or not (measured, BL-7075, ADR-1783). At level 0
/// the SHA-1 schemes join the profile's (measured, BL-7142, ADR-1797). Without an option, the lists of the system's
/// <c>openssl.cnf</c> replace the profile's (<see cref="OpenSslSystemPolicy" />, ADR-1879).
/// </summary>
internal static class CurvesAndSignatureAlgorithms
{
    // The TLS 1.2 authentication each signature scheme signs for; a scheme not here signs for no TLS 1.2 suite.
    private static readonly FrozenDictionary<ushort, Tls12Authentication> SignerBySignatureScheme =
        new (Tls12Authentication Signer, ushort[] Schemes)[]
        {
            (Tls12Authentication.Rsa, [0x0201, 0x0301, 0x0401, 0x0501, 0x0601, 0x0804, 0x0805, 0x0806, 0x0809, 0x080a, 0x080b]),
            (Tls12Authentication.Dss, [0x0202, 0x0302, 0x0402, 0x0502, 0x0602]),
            (Tls12Authentication.Ecdsa, [0x0203, 0x0303, 0x0403, 0x0503, 0x0603, 0x0807, 0x0808]),
        }.SelectMany(row => row.Schemes.Select(scheme => (scheme, row.Signer))).ToFrozenDictionary(row => row.scheme, row => row.Signer);

    /// <summary>Applies the options to <paramref name="profile" />.</summary>
    /// <param name="profile">The platform curl's profile.</param>
    /// <param name="options">The connection's TLS options.</param>
    /// <param name="matchesSchannelBuild">Whether to ignore both options, as curl's Schannel build does.</param>
    /// <param name="securityLevel">The OpenSSL security level a group or scheme must reach; 0 offers every one.</param>
    /// <param name="suiteB">The Suite B mode whose groups and schemes replace the ones the options name, once those are read.</param>
    /// <returns>The profile to offer, or the failure that stops the handshake before it starts.</returns>
    public static (ClientHelloProfile? Profile, ConnectResult? Failure) Apply(ClientHelloProfile profile, TlsClientOptions options, bool matchesSchannelBuild, int securityLevel, OpenSslSuiteB? suiteB = null) =>
        matchesSchannelBuild ? (profile, null) : ApplyAsOpenSslBuild(profile, options, securityLevel, suiteB);

    private static (ClientHelloProfile? Profile, ConnectResult? Failure) ApplyAsOpenSslBuild(ClientHelloProfile profile, TlsClientOptions options, int securityLevel, OpenSslSuiteB? suiteB)
    {
        var groups = ReadCurves(profile, options.Curves ?? options.SystemPolicy.Groups, securityLevel);
        if (groups is null)
        {
            return (null, ConnectResult.Failed(CurlExitCode.SslCipher, TlsFailureMessages.CurvesListRefused(options.Curves!)));
        }

        var schemes = ReadSignatureAlgorithms(profile, options.SignatureAlgorithms ?? options.SystemPolicy.SignatureAlgorithms, securityLevel);
        if (schemes is null)
        {
            return (null, ConnectResult.Failed(CurlExitCode.SslCipher, TlsFailureMessages.SignatureAlgorithmsRefused(options.SignatureAlgorithms!)));
        }

        var applied = profile with { SupportedGroups = groups.Groups, KeyShareGroups = groups.KeyShares, SignatureAlgorithms = [.. schemes.Where(scheme => OfferedSecurityLevel.OfSignatureScheme(scheme) >= securityLevel)] };
        return Offer(InSuiteB(applied, options, suiteB), ReachesTls13(options));
    }

    private static ClientHelloProfile InSuiteB(ClientHelloProfile applied, TlsClientOptions options, OpenSslSuiteB? suiteB) =>
        suiteB?.Narrow(applied, (options.Curves ?? options.SystemPolicy.Groups) is not null) ?? applied;

    /// <summary>
    /// Returns <paramref name="suites" /> without each TLS 1.2-and-below suite whose server authentication none of
    /// <paramref name="schemes" /> can sign for, as OpenSSL leaves it out of the ClientHello (measured with curl 8.24.0 and
    /// OpenSSL 3.5.10, BL-7230): RSA schemes keep the RSA suites, static RSA key exchange included; ECDSA, Ed25519 and Ed448
    /// ones the ECDSA suites; DSA ones the DSS suites. Anonymous and TLS 1.3 suites are kept.
    /// </summary>
    /// <param name="suites">The suites about to be offered.</param>
    /// <param name="schemes">The signature schemes TLS 1.2 is offered.</param>
    /// <returns>The suites to offer, in their order.</returns>
    internal static ushort[] WithoutUnsignableSuites(IReadOnlyList<ushort> suites, IReadOnlyList<ushort> schemes)
    {
        var signers = schemes.Select(scheme => SignerBySignatureScheme.GetValueOrDefault(scheme, Tls12Authentication.Anonymous)).ToHashSet();
        return [.. suites.Where(code => Tls12CipherSuite.Find(code) is not { } suite || suite.Authentication == Tls12Authentication.Anonymous || signers.Contains(suite.Authentication))];
    }

    private static OfferedGroups? ReadCurves(ClientHelloProfile profile, string? curves, int securityLevel) =>
        curves is null
            ? new OfferedGroups(ReachingLevel(profile.SupportedGroups, securityLevel), ReachingLevel(profile.KeyShareGroups, securityLevel))
            : OpenSslGroupList.Parse(curves, profile, securityLevel);

    private static ushort[] ReachingLevel(IReadOnlyList<ushort> groups, int securityLevel) =>
        [.. groups.Where(group => OfferedSecurityLevel.OfGroup(group) >= securityLevel)];

    private static IReadOnlyList<ushort>? ReadSignatureAlgorithms(ClientHelloProfile profile, string? signatureAlgorithms, int securityLevel) =>
        signatureAlgorithms is not null ? OpenSslSignatureAlgorithmList.Parse(signatureAlgorithms)
            : securityLevel == 0 ? [.. profile.SignatureAlgorithms.SelectMany(WithSha1AfterSha224)]
            : profile.SignatureAlgorithms;

    // OpenSSL lists a key type's SHA-1 scheme right after its SHA-224 one.
    private static ushort[] WithSha1AfterSha224(ushort scheme) => scheme switch
    {
        TlsSignatureScheme.EcdsaSha224 => [scheme, TlsSignatureScheme.EcdsaSha1],
        TlsSignatureScheme.RsaPkcs1Sha224 => [scheme, TlsSignatureScheme.RsaPkcs1Sha1],
        TlsSignatureScheme.DsaSha224 => [scheme, TlsSignatureScheme.DsaSha1],
        _ => [scheme],
    };

    private static bool ReachesTls13(TlsClientOptions options) => options.MaximumVersion is TlsVersion.SystemDefault or TlsVersion.Tls13;

    private static (ClientHelloProfile? Profile, ConnectResult? Failure) Offer(ClientHelloProfile applied, bool reachesTls13) =>
        reachesTls13 ? OfferWithTls13(applied) : OfferBelowTls13(applied);

    // Offering TLS 1.3, the profile, unless it leaves no group TLS 1.3 can use (even when
    // TLS 1.2 is offered too), no signature scheme the client can check, or no key share.
    private static (ClientHelloProfile? Profile, ConnectResult? Failure) OfferWithTls13(ClientHelloProfile applied) =>
        !applied.SupportedGroups.Any(TlsNamedGroup.CanShare) ? Failed(TlsFailureMessages.OpenSslNoSuitableGroups)
        : ClientHelloProfileMapping.CheckableSignatureAlgorithms(applied).Count == 0 ? Failed(TlsFailureMessages.OpenSslNoSuitableSignatureAlgorithm)
        : applied.KeyShareGroups.Count == 0 ? Failed(TlsFailureMessages.OpenSslNoSuitableKeyShare)
        : (applied, null);

    // Under a TLS 1.2 ceiling no group is no failure - the ClientHello leaves the group
    // extensions out - but no scheme TLS 1.2 can check leaves no suite to run (measured,
    // BL-1094).
    private static (ClientHelloProfile? Profile, ConnectResult? Failure) OfferBelowTls13(ClientHelloProfile applied) =>
        ClientHelloProfileMapping.Tls12SignatureAlgorithms(applied).Count == 0 ? Failed(TlsFailureMessages.OpenSslNoCiphersAvailable) : (applied, null);

    private static (ClientHelloProfile? Profile, ConnectResult? Failure) Failed(string message) =>
        (null, ConnectResult.Failed(CurlExitCode.SslConnectError, message));
}
