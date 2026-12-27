using System.Collections.Frozen;
using System.Net.Security;

namespace Curl.Networking;

/// <summary>
/// Expands a <c>--ciphers</c> value as OpenSSL 3's <c>SSL_CTX_set_cipher_list</c> does
/// (ADR-0817): a leading <c>DEFAULT</c>, aliases such as <c>HIGH</c>, <c>aRSA</c> or
/// <c>ECDHE</c> joined by <c>+</c> into their intersection, the <c>!</c>, <c>-</c> and
/// <c>+</c> rule prefixes, and the <c>@STRENGTH</c> and <c>@SECLEVEL=n</c> commands, over
/// the TLS 1.2-and-below suites of <see cref="OpenSslCipherSuites" />' table in OpenSSL's
/// <c>ALL</c> order. An entry starting <c>TLS_</c> that names a suite is that suite
/// (ADR-0011); an unknown alias is skipped; an invalid command fails the whole value.
/// </summary>
internal sealed class OpenSslCipherString
{
    private const string DefaultKeyword = "DEFAULT";
    private const string SecurityLevelCommand = "SECLEVEL=";
    private const string StrengthCommand = "STRENGTH";
    private const string IanaNamePrefix = "TLS_";
    private const string RulePrefixes = "-+!@";

    private static readonly Rule[] PrefixedRules = [Rule.Delete, Rule.MoveToEnd, Rule.Kill, Rule.Command];

    // Each alias and the suites (by OpenSSL name) it selects, as curl 8.24.0 on OpenSSL 3.5.10 offers them (BL-7455).
    // PSK and SRP suites are selected too, and never offered: a list of them alone is exit 35, not 59.
    private static readonly (string Alias, Func<string, bool> Selects)[] AliasRules =
    [
        ("ALL", name => !IsNull(name)),
        ("COMPLEMENTOFALL", IsNull), ("eNULL", IsNull), ("NULL", IsNull),
        ("COMPLEMENTOFDEFAULT", name => !IsNull(name) && !IsDefault(name)),
        ("HIGH", name => !IsNull(name) && !IsCcm8(name)),
        ("MEDIUM", IsCcm8),
        ("aNULL", IsAnonymous),
        ("kECDHE", IsAnyEcdhe), ("kEECDH", IsAnyEcdhe), ("ECDH", IsAnyEcdhe), ("ECDHE", IsEcdhe), ("EECDH", IsEcdhe),
        ("AECDH", name => name.StartsWith("AECDH-", StringComparison.Ordinal)),
        ("kDHE", IsAnyDhe), ("kEDH", IsAnyDhe), ("DH", IsAnyDhe), ("DHE", IsDhe), ("EDH", IsDhe),
        ("ADH", name => name.StartsWith("ADH-", StringComparison.Ordinal)),
        ("kRSA", IsRsaKeyExchange), ("RSA", IsRsaKeyExchange),
        ("aRSA", name => !IsEcdsa(name) && !IsDss(name) && !IsAnonymous(name) && !IsPreShared(name)),
        ("aECDSA", IsEcdsa), ("ECDSA", IsEcdsa),
        ("aDSS", IsDss), ("DSS", IsDss),
        ("AES", Holds("AES")), ("AES128", Holds("AES128")), ("AES256", Holds("AES256")),
        ("AESGCM", name => Holds("AES")(name) && IsGcm(name)),
        ("AESCCM", name => Holds("AES")(name) && Holds("CCM")(name)),
        ("AESCCM8", IsCcm8),
        ("CHACHA20", Holds("CHACHA20")),
        ("ARIA", Holds("ARIA")), ("ARIA128", Holds("ARIA128")), ("ARIA256", Holds("ARIA256")), ("ARIAGCM", Holds("ARIA")),
        ("CAMELLIA", Holds("CAMELLIA")), ("CAMELLIA128", Holds("CAMELLIA128")), ("CAMELLIA256", Holds("CAMELLIA256")),
        ("CBC", name => !IsNull(name) && !IsGcm(name) && !Holds("CCM")(name) && !Holds("CHACHA20")(name)),
        ("SHA1", HasSha1Mac), ("SHA", HasSha1Mac),
        ("MD5", HasMd5Mac),
        ("SHA256", name => !IsGcm(name) && name.EndsWith("SHA256", StringComparison.Ordinal)),
        ("SHA384", name => !IsGcm(name) && name.EndsWith("SHA384", StringComparison.Ordinal)),
        ("SSLv3", name => (HasSha1Mac(name) || HasMd5Mac(name)) && !IsAnyEcdhe(name)),
        ("TLSv1", IsTls10Ecdhe), ("TLSv1.0", IsTls10Ecdhe),
        ("TLSv1.2", name => !HasSha1Mac(name) && !HasMd5Mac(name)),
        ("PSK", Holds("PSK")), ("kPSK", Holds("PSK")), ("aPSK", Holds("PSK")),
        ("kRSAPSK", Holds("PSK")), ("kECDHEPSK", Holds("PSK")), ("kDHEPSK", Holds("PSK")),
        ("SRP", Holds("SRP-")), ("kSRP", Holds("SRP-")), ("aSRP", Holds("SRP-")),
    ];

    // Suite B's aliases, in their own order rather than the table's. Only their suites are taken: Curl does not narrow
    // the groups and signature schemes as OpenSSL's Suite B mode does.
    private static readonly (string Alias, string[] Names)[] SuiteBAliases =
    [
        ("SUITEB128", ["ECDHE-ECDSA-AES128-GCM-SHA256", "ECDHE-ECDSA-AES256-GCM-SHA384"]),
        ("SUITEB128ONLY", ["ECDHE-ECDSA-AES128-GCM-SHA256"]),
        ("SUITEB192", ["ECDHE-ECDSA-AES256-GCM-SHA384"]),
    ];

    private static readonly FrozenDictionary<string, TlsCipherSuite[]> SuitesByAlias = BuildSuitesByAlias();

    private readonly string _value;
    private readonly List<TlsCipherSuite> _active = [];
    private readonly HashSet<TlsCipherSuite> _killed = [];
    private int _position;
    private int? _securityLevel;

    private OpenSslCipherString(string value) => _value = value;

    private enum Rule
    {
        Add,
        Delete,
        Kill,
        MoveToEnd,
        Command,
    }

    /// <summary>
    /// Expands one <c>--ciphers</c> value into the suites it selects, in order.
    /// </summary>
    /// <param name="value">The option value.</param>
    /// <returns>
    /// The selected suites, possibly none; <see langword="null" /> when the value holds an
    /// invalid command (an empty alias, or <c>@</c> with neither <c>STRENGTH</c> nor
    /// <c>SECLEVEL=0</c> to <c>5</c>), which OpenSSL refuses outright.
    /// </returns>
    public static IReadOnlyList<TlsCipherSuite>? Expand(string value)
    {
        var expansion = new OpenSslCipherString(value);
        return expansion.ApplyAllRules() ? expansion._active : null;
    }

    /// <summary>
    /// Returns the level the last <c>@SECLEVEL=</c> command OpenSSL applies in a <c>--ciphers</c> value sets. A
    /// command in the skipped rest of an element, after an unknown alias or another command, sets nothing
    /// (measured with curl 8.24.0, BL-6975).
    /// </summary>
    /// <param name="value">The option value.</param>
    /// <returns>The level, 0 to 5, or <see langword="null" /> when no command sets one.</returns>
    public static int? SecurityLevelIn(string value)
    {
        var expansion = new OpenSslCipherString(value);
        expansion.ApplyAllRules();
        return expansion._securityLevel;
    }

    private static Func<string, bool> Holds(string part) => name => name.Contains(part, StringComparison.Ordinal);

    private static bool IsEcdhe(string name) => name.StartsWith("ECDHE-", StringComparison.Ordinal);

    private static bool IsAnyEcdhe(string name) => IsEcdhe(name) || name.StartsWith("AECDH-", StringComparison.Ordinal);

    private static bool IsDhe(string name) => name.StartsWith("DHE-", StringComparison.Ordinal);

    private static bool IsAnyDhe(string name) => IsDhe(name) || name.StartsWith("ADH-", StringComparison.Ordinal);

    private static bool IsAnonymous(string name) => name.StartsWith("ADH-", StringComparison.Ordinal) || name.StartsWith("AECDH-", StringComparison.Ordinal);

    // PSK and SRP suites are left out of the RSA aliases, as OpenSSL leaves the key exchanges out; none is ever offered.
    private static bool IsPreShared(string name) => name.Contains("PSK", StringComparison.Ordinal) || name.StartsWith("SRP-", StringComparison.Ordinal);

    private static bool IsRsaKeyExchange(string name) => !IsAnyEcdhe(name) && !IsAnyDhe(name) && !IsPreShared(name);

    private static bool IsEcdsa(string name) => name.Contains("ECDSA", StringComparison.Ordinal);

    private static bool IsDss(string name) => name.Contains("-DSS-", StringComparison.Ordinal);

    private static bool IsGcm(string name) => name.Contains("GCM", StringComparison.Ordinal);

    private static bool IsNull(string name) => name.Contains("NULL", StringComparison.Ordinal);

    private static bool IsCcm8(string name) => name.Contains("CCM8", StringComparison.Ordinal);

    private static bool IsDefault(string name) =>
        OpenSslCipherSuites.DefaultTls12Suites.Contains(OpenSslCipherSuites.Find(name)!.Value);

    private static bool HasSha1Mac(string name) => name.EndsWith("-SHA", StringComparison.Ordinal);

    private static bool HasMd5Mac(string name) => name.EndsWith("-MD5", StringComparison.Ordinal);

    private static bool IsTls10Ecdhe(string name) => HasSha1Mac(name) && IsAnyEcdhe(name);

    private static FrozenDictionary<string, TlsCipherSuite[]> BuildSuitesByAlias()
    {
        var names = OpenSslCipherSuites.AliasedTls12Names;
        var byAlias = AliasRules.ToDictionary(
            rule => rule.Alias,
            rule => names.Where(entry => rule.Selects(entry.OpenSslName)).Select(entry => entry.Suite).ToArray(),
            StringComparer.Ordinal);
        foreach (var (openSslName, suite) in OpenSslCipherSuites.NamedTls12Suites)
        {
            byAlias[openSslName] = [suite];
        }

        foreach (var (alias, suiteNames) in SuiteBAliases)
        {
            byAlias[alias] = [.. suiteNames.Select(name => OpenSslCipherSuites.Find(name)!.Value)];
        }

        return byAlias.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static bool IsSeparator(char ch) => ch is ':' or ' ' or ';' or ',';

    private static bool IsAliasCharacter(char ch) => char.IsAsciiLetterOrDigit(ch) || "-_.=".Contains(ch);

    // The rule a prefix character starts; any other character starts an Add rule.
    private static Rule RuleOf(char ch)
    {
        var index = RulePrefixes.IndexOf(ch, StringComparison.Ordinal);
        return index < 0 ? Rule.Add : PrefixedRules[index];
    }

    // A TLS 1.2 CCM_8 suite's IANA name ends _CCM_8; TLS_AES_128_CCM_8_SHA256 goes on.
    private static bool IsCcm8Suite(string name) => name.EndsWith("_CCM_8", StringComparison.Ordinal) || name.Contains("_CCM_8_", StringComparison.Ordinal);

    /// <summary>Returns the strength bits OpenSSL sorts <c>@STRENGTH</c> by and holds to the security level.</summary>
    /// <param name="suite">The suite.</param>
    /// <returns>0 for no encryption, 64 for CCM_8, 112, 128 or 256.</returns>
    internal static int StrengthBitsOf(TlsCipherSuite suite)
    {
        var name = suite.ToString();
        if (name.Contains("_NULL_", StringComparison.Ordinal))
        {
            return 0;
        }

        // OpenSSL counts a CCM_8 suite as 64 bits, below HIGH.
        if (IsCcm8Suite(name))
        {
            return 64;
        }

        if (name.Contains("_256_", StringComparison.Ordinal) || name.Contains("CHACHA20", StringComparison.Ordinal))
        {
            return 256;
        }

        return name.Contains("3DES", StringComparison.Ordinal) ? 112 : 128;
    }

    private bool ApplyAllRules()
    {
        if (_value.StartsWith(DefaultKeyword, StringComparison.Ordinal))
        {
            ApplyRule(Rule.Add, OpenSslCipherSuites.DefaultTls12Suites);
            _position = DefaultKeyword.Length;
        }

        var valid = true;
        while (_position < _value.Length)
        {
            valid &= ApplyNextRule();
        }

        return valid;
    }

    private bool ApplyNextRule()
    {
        var ch = _value[_position];
        if (IsSeparator(ch))
        {
            _position++;
            return true;
        }

        var rule = RuleOf(ch);
        _position += rule == Rule.Add ? 0 : 1;
        if (rule == Rule.Command)
        {
            return ApplyCommand();
        }

        var (valid, suites) = ReadAliases();
        if (suites is null)
        {
            // OpenSSL skips the rest of an element it found nothing for; after a found
            // selection an '@' command may follow in the same element.
            SkipToSeparator();
        }
        else
        {
            ApplyRule(rule, suites);
        }

        return valid;
    }

    // Aliases and suite names joined by '+'; null suites for a selection naming an unknown one.
    private (bool Valid, IReadOnlyList<TlsCipherSuite>? Suites) ReadAliases()
    {
        IEnumerable<TlsCipherSuite>? selected = null;
        while (true)
        {
            var word = ReadWord();
            if (word.Length == 0)
            {
                _position++;
                return (false, null);
            }

            if (SuitesNamed(word) is not { } suites)
            {
                return (true, null);
            }

            selected = selected is null ? suites : selected.Intersect(suites);
            if (_position >= _value.Length || _value[_position] != '+')
            {
                return (true, selected.ToArray());
            }

            _position++;
        }
    }

    // The suites of an alias or an OpenSSL name, else the one an IANA name names; a TLS 1.3 one is never selected.
    private static TlsCipherSuite[]? SuitesNamed(string word)
    {
        if (SuitesByAlias.TryGetValue(word, out var suites))
        {
            return suites;
        }

        return word.StartsWith(IanaNamePrefix, StringComparison.Ordinal) && OpenSslCipherSuites.Find(word) is { } named && !OpenSslCipherSuites.IsTls13(named) ? [named] : null;
    }

    private string ReadWord()
    {
        var start = _position;
        while (_position < _value.Length && IsAliasCharacter(_value[_position]))
        {
            _position++;
        }

        return _value[start.._position];
    }

    private void SkipToSeparator()
    {
        while (_position < _value.Length && !IsSeparator(_value[_position]))
        {
            _position++;
        }
    }

    private bool ApplyCommand()
    {
        var word = ReadWord();
        var setsSecurityLevel = IsSecurityLevel(word);
        var valid = word == StrengthCommand || setsSecurityLevel;
        if (setsSecurityLevel)
        {
            _securityLevel = word[^1] - '0';
        }

        if (word == StrengthCommand)
        {
            var sorted = _active.OrderByDescending(StrengthBitsOf).ToArray();
            _active.Clear();
            _active.AddRange(sorted);
        }

        _position += word.Length == 0 ? 1 : 0;
        SkipToSeparator();
        return valid;
    }

    // @SECLEVEL=0 to 5. The level removes no suite from the list; the handshake offers only those that reach it
    // (OfferedSecurityLevel), and the server's certificates are held to it (ServerCertificateVerification.SecurityLevel).
    private static bool IsSecurityLevel(string word) =>
        word.Length == SecurityLevelCommand.Length + 1
        && word.StartsWith(SecurityLevelCommand, StringComparison.Ordinal)
        && word[^1] is >= '0' and <= '5';

    private void ApplyRule(Rule rule, IReadOnlyList<TlsCipherSuite> suites)
    {
        switch (rule)
        {
            case Rule.Add:
                _active.AddRange(suites.Where(suite => !_killed.Contains(suite) && !_active.Contains(suite)).ToArray());
                break;
            case Rule.Kill:
                _killed.UnionWith(suites);
                _active.RemoveAll(suites.Contains);
                break;
            case Rule.Delete:
                _active.RemoveAll(suites.Contains);
                break;
            default:
                var moved = _active.Where(suites.Contains).ToArray();
                _active.RemoveAll(suites.Contains);
                _active.AddRange(moved);
                break;
        }
    }
}
