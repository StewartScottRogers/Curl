using System.Collections.Frozen;

using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// What the hand-built client offers under a <see cref="WindowsTlsPolicy" /> (BL-7590, ADR-2042): the Schannel profile's cipher
/// suites that Windows allows, in Windows' order, the groups and signature algorithms Windows lists that the client can use, and the
/// versions that are left of the range the options ask for. The handshakes refuse a server that answers with anything else.
/// </summary>
/// <param name="Profile">The profile to offer.</param>
/// <param name="Options">The options with the range that is left; the options as given when none is.</param>
/// <param name="Failure">Schannel's refusal when nothing is left to offer, otherwise <see langword="null" />.</param>
internal sealed record WindowsTlsOffer(ClientHelloProfile Profile, TlsClientOptions Options, ConnectResult? Failure)
{
    /// <summary>Gets the options before the build's range or Windows narrowed them, which a QUIC handshake keeps to (ADR-2057).</summary>
    internal TlsClientOptions OptionsAsGiven { get; private init; } = Options;

    /// <summary>Gets the length in bits of the shortest RSA key a server may have for an RSA key exchange.</summary>
    internal int MinimumRsaKeyExchangeBits { get; private init; }

    // Windows' names for the suites of the Schannel profile. A suite Windows allows that curl was not measured to offer stays out.
    private static readonly FrozenDictionary<string, ushort> SuiteCodes = new Dictionary<string, ushort>
    {
        ["TLS_AES_256_GCM_SHA384"] = 0x1302,
        ["TLS_AES_128_GCM_SHA256"] = 0x1301,
        ["TLS_ECDHE_ECDSA_WITH_AES_256_GCM_SHA384"] = 0xc02c,
        ["TLS_ECDHE_ECDSA_WITH_AES_128_GCM_SHA256"] = 0xc02b,
        ["TLS_ECDHE_RSA_WITH_AES_256_GCM_SHA384"] = 0xc030,
        ["TLS_ECDHE_RSA_WITH_AES_128_GCM_SHA256"] = 0xc02f,
        ["TLS_ECDHE_ECDSA_WITH_AES_256_CBC_SHA384"] = 0xc024,
        ["TLS_ECDHE_ECDSA_WITH_AES_128_CBC_SHA256"] = 0xc023,
        ["TLS_ECDHE_RSA_WITH_AES_256_CBC_SHA384"] = 0xc028,
        ["TLS_ECDHE_RSA_WITH_AES_128_CBC_SHA256"] = 0xc027,
        ["TLS_ECDHE_ECDSA_WITH_AES_256_CBC_SHA"] = 0xc00a,
        ["TLS_ECDHE_ECDSA_WITH_AES_128_CBC_SHA"] = 0xc009,
        ["TLS_ECDHE_RSA_WITH_AES_256_CBC_SHA"] = 0xc014,
        ["TLS_ECDHE_RSA_WITH_AES_128_CBC_SHA"] = 0xc013,
        ["TLS_RSA_WITH_AES_256_GCM_SHA384"] = 0x009d,
        ["TLS_RSA_WITH_AES_128_GCM_SHA256"] = 0x009c,
        ["TLS_RSA_WITH_AES_256_CBC_SHA256"] = 0x003d,
        ["TLS_RSA_WITH_AES_128_CBC_SHA256"] = 0x003c,
        ["TLS_RSA_WITH_AES_256_CBC_SHA"] = 0x0035,
        ["TLS_RSA_WITH_AES_128_CBC_SHA"] = 0x002f,
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    // Schannel's names for the groups the client has; the others of its table (secP160r1, nistP192 and the like) it has not.
    private static readonly FrozenDictionary<string, ushort> GroupCodes = new Dictionary<string, ushort>
    {
        ["curve25519"] = TlsNamedGroup.X25519,
        ["nistP256"] = TlsNamedGroup.Secp256r1,
        ["secP256r1"] = TlsNamedGroup.Secp256r1,
        ["nistP384"] = TlsNamedGroup.Secp384r1,
        ["secP384r1"] = TlsNamedGroup.Secp384r1,
        ["nistP521"] = TlsNamedGroup.Secp521r1,
        ["secP521r1"] = TlsNamedGroup.Secp521r1,
        ["brainpoolP256r1"] = TlsNamedGroup.BrainpoolP256r1,
        ["brainpoolP384r1"] = TlsNamedGroup.BrainpoolP384r1,
        ["brainpoolP512r1"] = TlsNamedGroup.BrainpoolP512r1,
        ["x25519_mlkem768"] = TlsNamedGroup.X25519MlKem768,
        ["secp256r1_mlkem768"] = TlsNamedGroup.SecP256r1MlKem768,
        ["secp384r1_mlkem1024"] = TlsNamedGroup.SecP384r1MlKem1024,
        ["mlkem512"] = TlsNamedGroup.MlKem512,
        ["mlkem768"] = TlsNamedGroup.MlKem768,
        ["mlkem1024"] = TlsNamedGroup.MlKem1024,
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private static readonly ushort[] FipsGroups = [TlsNamedGroup.Secp256r1, TlsNamedGroup.Secp384r1, TlsNamedGroup.Secp521r1];

    private static readonly FrozenDictionary<string, ushort> SignatureCodes = new Dictionary<string, ushort>
    {
        ["RSAE-PSS/SHA256"] = 0x0804,
        ["RSAE-PSS/SHA384"] = 0x0805,
        ["RSAE-PSS/SHA512"] = 0x0806,
        ["RSA/SHA256"] = 0x0401,
        ["RSA/SHA384"] = 0x0501,
        ["RSA/SHA512"] = 0x0601,
        ["RSA/SHA1"] = 0x0201,
        ["ECDSA/SHA256"] = 0x0403,
        ["ECDSA/SHA384"] = 0x0503,
        ["ECDSA/SHA512"] = 0x0603,
        ["ECDSA/SHA1"] = 0x0203,
        ["DSA/SHA1"] = 0x0202,
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    // The suites of the profile that each entry of WindowsTlsPolicy.AlgorithmKeys takes out.
    private static readonly FrozenDictionary<string, ushort[]> SuitesOfAlgorithm = new Dictionary<string, ushort[]>
    {
        [@"Ciphers\AES 128/128"] = [0x1301, 0xc02b, 0xc02f, 0xc023, 0xc027, 0xc009, 0xc013, 0x009c, 0x003c, 0x002f],
        [@"Ciphers\AES 256/256"] = [0x1302, 0xc02c, 0xc030, 0xc024, 0xc028, 0xc00a, 0xc014, 0x009d, 0x003d, 0x0035],
        [@"Hashes\SHA"] = [0xc00a, 0xc009, 0xc014, 0xc013, 0x0035, 0x002f],
        [@"Hashes\SHA256"] = [0x1301, 0xc02b, 0xc02f, 0xc023, 0xc027, 0x009c, 0x003d, 0x003c],
        [@"Hashes\SHA384"] = [0x1302, 0xc02c, 0xc030, 0xc024, 0xc028, 0x009d],
        [@"KeyExchangeAlgorithms\ECDH"] = [0x1302, 0x1301, 0xc02c, 0xc02b, 0xc030, 0xc02f, 0xc024, 0xc023, 0xc028, 0xc027, 0xc00a, 0xc009, 0xc014, 0xc013],
        [@"KeyExchangeAlgorithms\PKCS"] = [0x009d, 0x009c, 0x003d, 0x003c, 0x0035, 0x002f],
    }.ToFrozenDictionary();

    // The curve a suite's name may end in, which Windows 10 and later leave unread.
    private static readonly string[] CurveSuffixes = ["_P256", "_P384", "_P521"];

    /// <summary>What a curl build offers: the Schannel build under the policy, the OpenSSL build its whole profile.</summary>
    /// <param name="matchesSchannelBuild">Whether curl's Schannel build is matched.</param>
    /// <param name="options">The options.</param>
    /// <param name="policy">What Windows allows; everything when it is <see langword="null" />.</param>
    /// <returns>What to offer.</returns>
    internal static WindowsTlsOffer ForBuild(bool matchesSchannelBuild, TlsClientOptions options, WindowsTlsPolicy? policy)
    {
        if (!matchesSchannelBuild)
        {
            return new WindowsTlsOffer(ClientHelloProfile.OpenSsl, options, null);
        }

        var allowed = policy ?? WindowsTlsPolicy.None;
        return Of(ClientHelloProfile.Schannel, SchannelAlgorithmList.WithLegacyCredentialRange(options, matchesSchannelBuild), allowed) with
        {
            OptionsAsGiven = options,
            MinimumRsaKeyExchangeBits = allowed.MinimumRsaKeyExchangeBits,
        };
    }

    /// <summary>Narrows a profile and the options' version range to what the policy allows.</summary>
    /// <param name="profile">The Schannel profile.</param>
    /// <param name="options">The options.</param>
    /// <param name="policy">What Windows allows.</param>
    /// <returns>What to offer.</returns>
    internal static WindowsTlsOffer Of(ClientHelloProfile profile, TlsClientOptions options, WindowsTlsPolicy policy)
    {
        if (policy == WindowsTlsPolicy.None)
        {
            return new WindowsTlsOffer(profile, options, null);
        }

        var narrowed = Narrow(profile, policy);
        if (RangeLeft(options, version => !policy.DisabledVersions.Contains(version)) is null)
        {
            return new WindowsTlsOffer(narrowed, options, Refused(TlsFailureMessages.SchannelAlgorithmMismatch));
        }

        return RangeLeft(options, version => !policy.DisabledVersions.Contains(version) && HasSuiteFor(version, narrowed)) is var (lowest, highest)
            ? new WindowsTlsOffer(narrowed, WithRange(options, lowest, highest), null)
            : new WindowsTlsOffer(narrowed, options, Refused(TlsFailureMessages.SchannelNothingToOffer));
    }

    private static ConnectResult Refused(string message) => ConnectResult.Failed(CurlExitCode.SslConnectError, message);

    private static ClientHelloProfile Narrow(ClientHelloProfile profile, WindowsTlsPolicy policy)
    {
        ushort[] groups = [.. CodesOf(policy.Groups, GroupCodes, profile.SupportedGroups).Where(group => !policy.AllowsOnlyFipsGroups || FipsGroups.Contains(group))];
        var withLists = profile with
        {
            SupportedGroups = groups,
            KeyShareGroups = [.. groups.Where(TlsNamedGroup.CanShare)],
            SignatureAlgorithms = CodesOf(policy.SignatureAlgorithms, SignatureCodes, profile.SignatureAlgorithms),
        };
        ushort[] suites =
        [
            .. CodesOf(policy.CipherSuites?.Select(WithoutCurve), SuiteCodes, profile.CipherSuites)
                .Where(suite => !policy.DisabledAlgorithms.Any(algorithm => SuitesOfAlgorithm[algorithm].Contains(suite)))
                .Where(suite => CanAgreeOnAKey(suite, withLists)),
        ];
        return withLists with { CipherSuites = CurvesAndSignatureAlgorithms.WithoutUnsignableSuites(suites, ClientHelloProfileMapping.Tls12SignatureAlgorithms(withLists)) };
    }

    // The codes of the names the client knows; every code of the profile when Windows has no list.
    private static IReadOnlyList<ushort> CodesOf(IEnumerable<string>? names, FrozenDictionary<string, ushort> codes, IReadOnlyList<ushort> profileCodes) =>
        names is null ? profileCodes : [.. names.Where(codes.ContainsKey).Select(name => codes[name]).Distinct()];

    private static string WithoutCurve(string name) =>
        Array.Exists(CurveSuffixes, suffix => name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) ? name[..^5] : name;

    // An ECDHE suite needs a group TLS 1.2 has, and a TLS 1.3 suite a key share and a signature scheme.
    private static bool CanAgreeOnAKey(ushort suite, ClientHelloProfile profile) =>
        Tls12CipherSuite.Find(suite) is { } tls12
            ? tls12.KeyExchange != Tls12KeyExchange.Ecdhe || ClientHelloProfileMapping.Tls12SupportedGroups(profile).Count > 0
            : profile.KeyShareGroups.Count > 0 && profile.SignatureAlgorithms.Any(TlsSignatureScheme.IsCertificateVerifyScheme);

    private static bool HasSuiteFor(TlsVersion version, ClientHelloProfile profile) =>
        profile.CipherSuites.Any(suite => Tls12CipherSuite.Find(suite) is null == (version == TlsVersion.Tls13));

    // The highest version that is left and those that follow it downwards. One below a gap is not offered: the client offers one range.
    private static (TlsVersion Lowest, TlsVersion Highest)? RangeLeft(TlsClientOptions options, Func<TlsVersion, bool> isLeft)
    {
        var highest = Or(options.MaximumVersion, TlsVersion.Tls13);
        var floor = Or(options.MinimumVersion, TlsVersionRange.DefaultMinimumUnder(highest));
        while (highest >= floor && !isLeft(highest))
        {
            highest--;
        }

        return highest < floor ? null : (LowestJoined(highest, floor, isLeft), highest);
    }

    private static TlsVersion LowestJoined(TlsVersion highest, TlsVersion floor, Func<TlsVersion, bool> isLeft)
    {
        var lowest = highest;
        while (lowest > floor && isLeft(lowest - 1))
        {
            lowest--;
        }

        return lowest;
    }

    private static TlsVersion Or(TlsVersion version, TlsVersion systemDefault) => version == TlsVersion.SystemDefault ? systemDefault : version;

    // An end that has not moved stays as the options give it: the failure texts tell a range that was asked for from curl's own.
    private static TlsClientOptions WithRange(TlsClientOptions options, TlsVersion lowest, TlsVersion highest)
    {
        var minimum = options.MinimumVersion == TlsVersion.SystemDefault && lowest != TlsVersion.Tls13 ? TlsVersion.SystemDefault : lowest;
        var maximum = highest == TlsVersion.Tls13 ? options.MaximumVersion : highest;
        return (minimum, maximum) == (options.MinimumVersion, options.MaximumVersion)
            ? options
            : options with { MinimumVersion = minimum, MaximumVersion = maximum };
    }
}
