using System.Collections.Frozen;
using System.Net.Security;

using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// What the <c>system_default</c> section of the system's <c>openssl.cnf</c> holds every TLS connection of the OpenSSL
/// build to (BL-7301, ADR-1879): OpenSSL applies it to each <c>SSL_CTX</c>, and curl's own options then replace the
/// lists they name. Only the commands curl 8.24.0 was measured to keep are read: <c>CipherString</c>,
/// <c>Ciphersuites</c>, <c>Groups</c> (or <c>Curves</c>), <c>SignatureAlgorithms</c> and, of <c>Options</c>, the two that accept a
/// legacy server (BL-7310). curl sets its own
/// lowest and highest version, so <c>MinProtocol</c> and <c>MaxProtocol</c> change nothing.
/// </summary>
internal sealed record OpenSslSystemPolicy
{
    /// <summary>Gets the policy of a system that sets none.</summary>
    internal static OpenSslSystemPolicy None { get; } = new();

    // Where the OpenSSL of a Linux distribution or of Homebrew looks: Debian and Ubuntu, Fedora and Red Hat, Alpine, Arch
    // and SUSE, then macOS on Apple silicon and on Intel.
    private static readonly string[] UsualFiles =
    [
        "/usr/lib/ssl/openssl.cnf",
        "/etc/pki/tls/openssl.cnf",
        "/etc/ssl/openssl.cnf",
        "/opt/homebrew/etc/openssl@3/openssl.cnf",
        "/usr/local/etc/openssl@3/openssl.cnf",
    ];

    // OpenSSL sets up an init section's modules in order and stops at the first that fails: an unknown one, or one whose
    // section is missing. Those before ssl_conf therefore decide whether it is reached.
    private static readonly string[] ModulesWithASection = ["oid_section", "engines", "alg_section", "stbl_section", "providers", "random"];

    private static readonly Lazy<OpenSslSystemPolicy> OfThisComputer = new(() => Read(Environment.GetEnvironmentVariable, UsualFiles));

    /// <summary>Gets the security level <c>CipherString</c> sets with <c>@SECLEVEL=</c>, or <see langword="null" /> for OpenSSL's own.</summary>
    internal int? SecurityLevel { get; private init; }

    /// <summary>Gets the TLS 1.2-and-below suites <c>CipherString</c> selects, possibly none, or <see langword="null" /> for OpenSSL's default list.</summary>
    internal IReadOnlyList<TlsCipherSuite>? Tls12Suites { get; private init; }

    /// <summary>Gets the TLS 1.3 suites <c>Ciphersuites</c> names, possibly none, or <see langword="null" /> for OpenSSL's default list.</summary>
    internal IReadOnlyList<TlsCipherSuite>? Tls13Suites { get; private init; }

    /// <summary>Gets the usable <c>Groups</c> or <c>Curves</c> value, read as <c>--curves</c> is.</summary>
    internal string? Groups { get; private init; }

    /// <summary>Gets the usable <c>SignatureAlgorithms</c> value, read as <c>--sigalgs</c> is.</summary>
    internal string? SignatureAlgorithms { get; private init; }

    /// <summary>
    /// Gets a value indicating whether <c>Options</c> lets the first handshake go on with a server that sends no
    /// <c>renegotiation_info</c>: <c>UnsafeLegacyServerConnect</c> or <c>UnsafeLegacyRenegotiation</c> is on.
    /// </summary>
    internal bool AcceptsServerWithoutRenegotiationInfo => UnsafeLegacyServerConnect || UnsafeLegacyRenegotiation;

    private bool UnsafeLegacyServerConnect { get; init; }

    private bool UnsafeLegacyRenegotiation { get; init; }

    /// <summary>Gets the Suite B mode a <c>CipherString</c> turned on, which stays on, or <see langword="null" />.</summary>
    internal OpenSslSuiteB? SuiteB { get; private init; }

    /// <summary>Gets a value indicating whether OpenSSL's own level and suites stand.</summary>
    internal bool KeepsDefaultSuites => this is { SecurityLevel: null, Tls12Suites: null, Tls13Suites: null };

    /// <summary>Gets a value indicating whether OpenSSL's own groups and signature algorithms stand.</summary>
    internal bool KeepsDefaultGroupsAndSignatureAlgorithms => this is { Groups: null, SignatureAlgorithms: null };

    /// <summary>Gets every setting as one text, which tells two policies apart; <see langword="null" /> when nothing is set.</summary>
    internal string? Text => this == None ? null
        : string.Join('|', SecurityLevel, ListText(Tls12Suites), ListText(Tls13Suites), Groups, SignatureAlgorithms, AcceptsServerWithoutRenegotiationInfo ? "legacy-server" : null, SuiteB?.Name);

    /// <summary>Adds this computer's policy to the settings of the OpenSSL build.</summary>
    /// <param name="options">The settings the command line gives.</param>
    /// <param name="matchesSchannelBuild">Whether curl's Schannel build is matched, which reads no such file.</param>
    /// <returns>The settings, <paramref name="options" /> itself when this computer sets no policy.</returns>
    internal static TlsClientOptions AppliedTo(TlsClientOptions options, bool matchesSchannelBuild) =>
        matchesSchannelBuild ? options : OfThisComputer.Value.AddedTo(options);

    /// <summary>Adds this policy to the settings.</summary>
    /// <param name="options">The settings the command line gives.</param>
    /// <returns>The settings, <paramref name="options" /> itself when the policy sets nothing.</returns>
    internal TlsClientOptions AddedTo(TlsClientOptions options) =>
        this == None || options is null ? options! : options with { SystemPolicy = this };

    /// <summary>Reads the policy of the file <c>OPENSSL_CONF</c> names, else of the first usual file there is.</summary>
    /// <param name="environment">Reads an environment variable.</param>
    /// <param name="usualFiles">The files OpenSSL reads without the variable.</param>
    /// <returns>The policy; <see cref="None" /> when there is no file, it does not parse or a module in it fails.</returns>
    internal static OpenSslSystemPolicy Read(Func<string, string?> environment, IEnumerable<string> usualFiles)
    {
        string? path = environment("OPENSSL_CONF") ?? usualFiles.FirstOrDefault(File.Exists);
        return path is not null && OpenSslConfigurationFile.Read(path, environment) is { } file && SslSectionOf(file) is { } sslSection
            ? OfSslSection(file, sslSection)
            : None;
    }

    private static string? SslSectionOf(OpenSslConfigurationFile file)
    {
        foreach (var (name, value) in ModulesOf(file))
        {
            string module = ModuleNamed(name);
            if (module == "ssl_conf")
            {
                return value;
            }

            if (!ModulesWithASection.Contains(module) || file.Section(value) is null)
            {
                return null;
            }
        }

        return null;
    }

    private static IReadOnlyList<(string Name, string Value)> ModulesOf(OpenSslConfigurationFile file) =>
        file.Value(OpenSslConfigurationFile.DefaultSection, "openssl_conf") is { } section ? file.Section(section) ?? [] : [];

    // A module may be named twice, told apart by what follows the last dot.
    private static string ModuleNamed(string name)
    {
        int dot = name.LastIndexOf('.');
        return dot < 0 ? name : name[..dot];
    }

    // One entry that names no section fails the whole module (measured).
    private static OpenSslSystemPolicy OfSslSection(OpenSslConfigurationFile file, string sslSection)
    {
        var configurations = file.Section(sslSection) ?? [];
        string? systemDefault = configurations.FirstOrDefault(entry => entry.Name == "system_default").Value;
        return systemDefault is null || configurations.Any(entry => file.Section(entry.Value) is null)
            ? None
            : file.Section(systemDefault)!.Aggregate(None, (policy, command) => policy.With(command.Name, command.Value));
    }

    // One command more. OpenSSL takes a name in any case and past a dot, and goes on past a command it does not know or a
    // value it cannot use, which leaves what was set before.
    private OpenSslSystemPolicy With(string name, string value) =>
        name[(name.IndexOf('.') + 1)..].ToUpperInvariant() switch
        {
            "CIPHERSTRING" => WithCipherString(value),
            "CIPHERSUITES" => WithTls13Suites(value),
            var command => WithHandshakeCommand(command, value),
        };

    private OpenSslSystemPolicy WithHandshakeCommand(string command, string value) => command switch
    {
        "GROUPS" or "CURVES" => WithGroups(value),
        "SIGNATUREALGORITHMS" => WithSignatureAlgorithms(value),
        "OPTIONS" => WithOptions(value),
        _ => this,
    };

    // The names OpenSSL 3.5 takes in a client's Options, in any case, each with + or - before it or not (measured with curl
    // 8.24.0 on OpenSSL 3.5.10). The first it does not take - an unknown, empty or server-only one - ends the list, and
    // those before it stand.
    private static readonly FrozenSet<string> ClientOptionNames = new[]
    {
        "Bugs", "SessionTicket", "Compression", "EmptyFragments", "EncryptThenMac", "NoRenegotiation", "AllowNoDHEKEX",
        "PreferNoDHEKEX", "PrioritizeChaCha", "MiddleboxCompat", "AntiReplay", "ExtendedMasterSecret", "CANames", "KTLS",
        "TxCertificateCompression", "RxCertificateCompression", "KTLSTxZerocopySendfile", "IgnoreUnexpectedEOF",
        "UnsafeLegacyRenegotiation", "UnsafeLegacyServerConnect",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private OpenSslSystemPolicy WithOptions(string value)
    {
        var policy = this;
        foreach (var element in value.Split(',', StringSplitOptions.TrimEntries))
        {
            bool turnsOff = element.StartsWith('-');
            var name = turnsOff || element.StartsWith('+') ? element[1..] : element;
            if (!ClientOptionNames.Contains(name))
            {
                break;
            }

            policy = policy.WithOption(name.ToUpperInvariant(), !turnsOff);
        }

        return policy;
    }

    private OpenSslSystemPolicy WithOption(string name, bool on) => name switch
    {
        "UNSAFELEGACYSERVERCONNECT" => this with { UnsafeLegacyServerConnect = on },
        "UNSAFELEGACYRENEGOTIATION" => this with { UnsafeLegacyRenegotiation = on },
        _ => this,
    };

    private OpenSslSystemPolicy WithGroups(string value) =>
        OpenSslGroupList.Parse(value, ClientHelloProfile.OpenSsl) is null ? this : this with { Groups = value };

    private OpenSslSystemPolicy WithSignatureAlgorithms(string value) =>
        OpenSslSignatureAlgorithmList.Parse(value) is null ? this : this with { SignatureAlgorithms = value };

    // A level is set even by a value OpenSSL then refuses, and stays until another is named. OpenSSL's own level and list
    // are kept as null, so a file that spells them out, as Ubuntu's does, sets nothing.
    private OpenSslSystemPolicy WithCipherString(string value)
    {
        var suiteB = OpenSslSuiteB.NamedBy(value) ?? SuiteB;
        return this with
        {
            SuiteB = suiteB,
            SecurityLevel = OpenSslCipherString.SecurityLevelIn(value) is { } level ? NullWhenDefault(level) : SecurityLevel,
            Tls12Suites = suiteB?.Suites
                ?? (OpenSslCipherString.Expand(value) is { } suites ? NullWhenDefault(suites, OpenSslCipherSuites.DefaultTls12Suites) : Tls12Suites),
        };
    }

    // An empty value offers no TLS 1.3 suite; one that names only unknown suites is refused.
    private OpenSslSystemPolicy WithTls13Suites(string value)
    {
        var suites = OpenSslCipherSuites.ParseTls13List(value);
        return suites.Count == 0 && value.Length > 0 ? this : this with { Tls13Suites = NullWhenDefault(suites, OpenSslCipherSuites.DefaultTls13Suites) };
    }

    private static int? NullWhenDefault(int level) => level == OpenSslSecurityLevel.Default ? null : level;

    private static IReadOnlyList<TlsCipherSuite>? NullWhenDefault(IReadOnlyList<TlsCipherSuite> suites, IReadOnlyList<TlsCipherSuite> ofOpenSsl) =>
        suites.SequenceEqual(ofOpenSsl) ? null : suites;

    private static string? ListText(IReadOnlyList<TlsCipherSuite>? suites) => suites is null ? null : $"[{string.Join(':', suites)}]";
}
