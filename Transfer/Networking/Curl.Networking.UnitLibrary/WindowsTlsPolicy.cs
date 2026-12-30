using System.Security;

namespace Curl.Networking;

/// <summary>
/// What an administrator allows Windows' own TLS, Schannel, to use as a client (BL-7590, ADR-2042): the TLS versions, the
/// cipher suites, the key exchange groups, the signature algorithms and the shortest RSA key of an RSA key exchange.
/// <c>SslStream</c> and curl's Schannel build follow these by running on Schannel; <see cref="WindowsTlsOffer" /> holds the
/// hand-built client to them. A setting that exists but cannot be read allows nothing of its kind.
/// </summary>
internal sealed record WindowsTlsPolicy
{
    /// <summary>The key above Schannel's own settings.</summary>
    internal const string SchannelKey = @"SYSTEM\CurrentControlSet\Control\SecurityProviders\SCHANNEL";

    /// <summary>Where group policy, and MDM for the groups, writes the suites and groups.</summary>
    internal const string GroupPolicyKey = @"SOFTWARE\Policies\Microsoft\Cryptography\Configuration\SSL\00010002";

    /// <summary>Where MDM writes the suites.</summary>
    internal const string DeviceManagementKey = @"SYSTEM\CurrentControlSet\Control\Cryptography\MDMPolicies\SSL";

    /// <summary>Where Windows keeps the suites and groups that the TLS cmdlets change.</summary>
    internal const string LocalKey = @"SYSTEM\CurrentControlSet\Control\Cryptography\Configuration\Local\SSL\00010002";

    /// <summary>Where Windows keeps the signature algorithms.</summary>
    internal const string LocalSignatureKey = @"SYSTEM\CurrentControlSet\Control\Cryptography\Configuration\Local\SSL\00010003";

    /// <summary>Where security policy and MDM turn the FIPS mode on.</summary>
    internal const string FipsKey = @"SYSTEM\CurrentControlSet\Control\Lsa\FipsAlgorithmPolicy";

    /// <summary>Where MDM writes the lowest TLS version.</summary>
    internal const string DeviceManagementVersionKey = @"SOFTWARE\Microsoft\PolicyManager\current\device\Cryptography";

    /// <summary>The keys of single algorithms, below <see cref="SchannelKey" />, whose <c>Enabled</c> value 0 turns the algorithm off.</summary>
    internal static readonly string[] AlgorithmKeys =
    [
        @"Ciphers\AES 128/128",
        @"Ciphers\AES 256/256",
        @"Hashes\SHA",
        @"Hashes\SHA256",
        @"Hashes\SHA384",
        @"KeyExchangeAlgorithms\ECDH",
        @"KeyExchangeAlgorithms\PKCS",
    ];

    // Schannel's own minimum when the administrator sets none.
    private const int DefaultMinimumRsaKeyExchangeBits = 1024;

    // Stands for a value that exists and may not be read.
    private static readonly object Unreadable = new();

    private static readonly (TlsVersion Version, string Name)[] Versions =
        [(TlsVersion.Tls10, "1.0"), (TlsVersion.Tls11, "1.1"), (TlsVersion.Tls12, "1.2"), (TlsVersion.Tls13, "1.3")];

    // Only the public constructors of the Schannel build ask for it, which is the build of Windows.
#pragma warning disable CA1416
    private static readonly Lazy<WindowsTlsPolicy> OfThisComputer = new(() => Read(new WindowsRegistryTlsSettingsReader()));
#pragma warning restore CA1416

    /// <summary>Gets the policy that allows everything the client can do.</summary>
    internal static WindowsTlsPolicy None { get; } = new();

    /// <summary>Gets the TLS versions that are turned off.</summary>
    internal IReadOnlyList<TlsVersion> DisabledVersions { get; init; } = [];

    /// <summary>Gets the names of the allowed cipher suites in order of preference, or <see langword="null" /> when no list exists.</summary>
    internal IReadOnlyList<string>? CipherSuites { get; init; }

    /// <summary>Gets the names of the allowed key exchange groups in order of preference, or <see langword="null" /> when no list exists.</summary>
    internal IReadOnlyList<string>? Groups { get; init; }

    /// <summary>Gets the names of the allowed signature algorithms in order of preference, or <see langword="null" /> when no list exists.</summary>
    internal IReadOnlyList<string>? SignatureAlgorithms { get; init; }

    /// <summary>Gets the entries of <see cref="AlgorithmKeys" /> that are turned off.</summary>
    internal IReadOnlyList<string> DisabledAlgorithms { get; init; } = [];

    /// <summary>Gets a value indicating whether Windows runs in its FIPS mode, in which Schannel leaves out the groups that are not approved.</summary>
    internal bool AllowsOnlyFipsGroups { get; init; }

    /// <summary>Gets the length in bits of the shortest RSA key a server may have for an RSA key exchange.</summary>
    internal int MinimumRsaKeyExchangeBits { get; init; }

    /// <summary>Gets the settings that exist but could not be read, each as its registry path and the reason (BL-7618).</summary>
    internal IReadOnlyList<string> UnreadableSettings { get; init; } = [];

    /// <summary>Gets this computer's policy for the Schannel build.</summary>
    /// <param name="matchesSchannelBuild">Whether curl's Schannel build is matched; the OpenSSL build does not follow Windows' settings.</param>
    /// <returns>The policy, read once per process; <see cref="None" /> for the OpenSSL build.</returns>
    internal static WindowsTlsPolicy ForBuild(bool matchesSchannelBuild) => matchesSchannelBuild ? OfThisComputer.Value : None;

    /// <summary>Reads the policy.</summary>
    /// <param name="reader">Reads the registry.</param>
    /// <returns>The policy.</returns>
    internal static WindowsTlsPolicy Read(IWindowsTlsSettingsReader reader)
    {
        var recorder = new RefusalRecorder(reader);
        var policy = ReadAllowed(recorder);
        return policy with { UnreadableSettings = [.. recorder.Refusals.Distinct()] };
    }

    private static bool IsRefusal(Exception exception) => exception is SecurityException or UnauthorizedAccessException or IOException;

    private static WindowsTlsPolicy ReadAllowed(IWindowsTlsSettingsReader reader) => new()
    {
        DisabledVersions = [.. Versions.Where(version => IsOff(reader, version.Name) || IsBelowMinimum(reader, version.Name)).Select(version => version.Version)],
        CipherSuites = PolicyList(reader, GroupPolicyKey, "Functions") ?? PolicyList(reader, DeviceManagementKey, "CipherSuites") ?? NamesIn(ValueOf(reader, LocalKey, "Functions")),
        Groups = PolicyList(reader, GroupPolicyKey, "EccCurves") ?? NamesIn(ValueOf(reader, LocalKey, "EccCurves")),
        SignatureAlgorithms = NamesIn(ValueOf(reader, LocalSignatureKey, "Functions")),
        DisabledAlgorithms = [.. AlgorithmKeys.Where(algorithm => IsZeroOrUnreadable(ValueOf(reader, $@"{SchannelKey}\{algorithm}", "Enabled")))],
        AllowsOnlyFipsGroups = IsOnOrUnreadable(ValueOf(reader, FipsKey, "Enabled")) || IsOnOrUnreadable(ValueOf(reader, FipsKey, "MDMEnabled")),
        MinimumRsaKeyExchangeBits = BitsIn(ValueOf(reader, $@"{SchannelKey}\KeyExchangeAlgorithms\PKCS", "ClientMinKeyBitLength")),
    };

    // Enabled 0 turns a version off for every program. DisabledByDefault takes it out of what Schannel offers a program that,
    // like SslStream and curl, can only take versions away (SCH_CREDENTIALS).
    private static bool IsOff(IWindowsTlsSettingsReader reader, string version)
    {
        var key = $@"{SchannelKey}\Protocols\TLS {version}\Client";
        return IsZeroOrUnreadable(ValueOf(reader, key, "Enabled")) || IsOnOrUnreadable(ValueOf(reader, key, "DisabledByDefault"));
    }

    // Microsoft documents this MDM setting but not the form of its value: the version number in it is taken as the lowest
    // version, and a value without one leaves TLS 1.3 alone.
    private static bool IsBelowMinimum(IWindowsTlsSettingsReader reader, string version)
    {
        var value = ValueOf(reader, DeviceManagementVersionKey, "OverrideMinimumEnabledTLSVersionClient");
        if (value is null or "")
        {
            return false;
        }

        return string.CompareOrdinal(version, VersionIn(value as string ?? string.Empty)) < 0;
    }

    private static string VersionIn(string text) =>
        Array.Find(Versions, candidate => text.Contains(candidate.Name, StringComparison.Ordinal)).Name ?? "1.3";

    private static object? ValueOf(IWindowsTlsSettingsReader reader, string key, string name)
    {
        try
        {
            return reader.Read(key, name);
        }
        catch (Exception exception) when (IsRefusal(exception))
        {
            return Unreadable;
        }
    }

    private static bool IsZeroOrUnreadable(object? value) => value is not null && value is not (int and not 0);

    private static bool IsOnOrUnreadable(object? value) => value is not (null or 0);

    // A DWORD of 2^31 and above reads as a negative number.
    private static int BitsIn(object? value) => value switch
    {
        null => DefaultMinimumRsaKeyExchangeBits,
        int bits and >= 0 => bits,
        _ => int.MaxValue,
    };

    // A policy whose list is there but empty is one that is not configured.
    private static IReadOnlyList<string>? PolicyList(IWindowsTlsSettingsReader reader, string key, string name)
    {
        var value = ValueOf(reader, key, name);
        var names = NamesIn(value);
        return value is string or string[] && names!.Count == 0 ? null : names;
    }

    private static IReadOnlyList<string>? NamesIn(object? value) => value switch
    {
        null => null,
        string text => Split(text),
        string[] texts => [.. texts.SelectMany(Split)],
        _ => [],
    };

    private static string[] Split(string text) =>
        text.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    // Passes each read on, and keeps the path and the reason of one that is refused.
    private sealed class RefusalRecorder(IWindowsTlsSettingsReader reader) : IWindowsTlsSettingsReader
    {
        public List<string> Refusals { get; } = [];

        public object? Read(string key, string name)
        {
            try
            {
                return reader.Read(key, name);
            }
            catch (Exception exception) when (IsRefusal(exception))
            {
                Refusals.Add($@"HKEY_LOCAL_MACHINE\{key}\{name}: {exception.Message}");
                throw;
            }
        }
    }
}
