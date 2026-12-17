namespace Curl.Protocol.Abstractions;

/// <summary>
/// The SASL mechanisms the <c>AUTH=</c> login options prefer, accumulated one option at a time as curl 8.24.0's
/// <c>Curl_sasl_parse_url_auth_option</c> (<c>lib/curl_sasl.c</c>) accumulates its <c>prefmech</c> set, which POP3 and
/// SMTP read from <c>pop3_parse_url_options</c> and <c>smtp_parse_url_options</c>.
/// </summary>
/// <remarks>
/// Before any option the preferred set is every mechanism but EXTERNAL (<c>SASL_AUTH_DEFAULT</c>). <c>AUTH=*</c> sets
/// that default set again and ends the first-mechanism reset. The first <c>AUTH=&lt;mech&gt;</c> clears the default set
/// unless <c>AUTH=*</c> came before it; each one then adds its mechanism, so
/// <c>AUTH=GSSAPI;AUTH=PLAIN</c> prefers both. A value that is neither <c>*</c> nor a mechanism curl knows is refused.
/// </remarks>
public sealed class SaslMechanismPreference
{
    /// <summary>The login option value that prefers the default set of mechanisms.</summary>
    public const string AnyValue = "*";

    private const string External = "EXTERNAL";

    /// <summary>The SASL mechanisms curl 8.24.0 knows by name, in the case curl writes them.</summary>
    private static readonly string[] KnownMechanisms =
    [
        "LOGIN", "PLAIN", "CRAM-MD5", "DIGEST-MD5", "GSSAPI", External, "XOAUTH2", "OAUTHBEARER", "SCRAM-SHA-1", "SCRAM-SHA-256",
    ];

    private readonly HashSet<string> preferred = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether the next <c>AUTH=&lt;mech&gt;</c> clears the preferred set first, as curl's <c>resetprefs</c>.</summary>
    private bool clearsOnNextMechanism = true;

    /// <summary>Initializes a new instance of the <see cref="SaslMechanismPreference" /> class preferring the default mechanisms.</summary>
    public SaslMechanismPreference() => PreferDefault();

    /// <summary>Gets the mechanisms preferred so far, compared in any case.</summary>
    public IReadOnlySet<string> Preferred => preferred;

    /// <summary>Gets a value indicating whether an <c>AUTH=</c> option has been read.</summary>
    public bool OptionsGiven { get; private set; }

    /// <summary>Gets the <see cref="SaslRequest.RequiredMechanism" /> these options give: <see langword="null" /> without options, the mechanism when it is the only one preferred, otherwise <c>*</c>.</summary>
    public string? RequiredMechanism =>
        !OptionsGiven ? null
        : preferred.Count == 1 ? preferred.Single()
        : AnyValue;

    /// <summary>Gets the <see cref="SaslRequest.AllowedMechanisms" /> these options give: the preferred set when it names several mechanisms, otherwise <see langword="null" />.</summary>
    public IReadOnlySet<string>? AllowedMechanisms => OptionsGiven && preferred.Count > 1 && !IsDefault ? preferred : null;

    private bool IsDefault => preferred.SetEquals(KnownMechanisms.Where(mechanism => mechanism != External));

    /// <summary>
    /// Tells whether <paramref name="mechanism" /> is a SASL mechanism curl 8.24.0 knows, in any case.
    /// </summary>
    /// <param name="mechanism">A mechanism name.</param>
    /// <returns><see langword="true" /> when curl knows it.</returns>
    public static bool IsKnownMechanism(string mechanism) => KnownMechanisms.Contains(mechanism, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Splits login options at <c>;</c> as curl 8.24.0's <c>*_parse_url_options</c> loops walk them: its key scan runs
    /// through a <c>;</c> up to the next <c>=</c>, so an empty entry (a leading <c>;</c> or <c>;;</c>) makes a key such as
    /// <c>;AUTH</c> and is refused; one trailing <c>;</c> is allowed.
    /// </summary>
    /// <param name="options">The login options, or <see langword="null" /> for none.</param>
    /// <returns>The options in order, or <see langword="null" /> when curl refuses them because an entry is empty.</returns>
    public static IReadOnlyList<string>? SplitLoginOptions(string? options)
    {
        List<string> entries = [.. (options ?? string.Empty).Split(';')];
        if (entries[^1].Length == 0)
        {
            entries.RemoveAt(entries.Count - 1);
        }

        return entries.Contains(string.Empty) ? null : entries;
    }

    /// <summary>
    /// Reads the value of one <c>AUTH=</c> option.
    /// </summary>
    /// <param name="value">What follows <c>AUTH=</c>.</param>
    /// <returns><see langword="false" /> when curl refuses it: empty, or neither <c>*</c> nor a mechanism it knows.</returns>
    public bool TryAdd(string value)
    {
        if (value == AnyValue)
        {
            clearsOnNextMechanism = false;
            PreferDefault();
        }
        else if (KnownMechanisms.FirstOrDefault(mechanism => mechanism.Equals(value, StringComparison.OrdinalIgnoreCase)) is { } known)
        {
            AddMechanism(known);
        }
        else
        {
            return false;
        }

        OptionsGiven = true;
        return true;
    }

    /// <summary>Prefers no mechanism at all, as POP3's <c>AUTH=+APOP</c> does; a later <c>AUTH=&lt;mech&gt;</c> still starts from this empty set.</summary>
    public void PreferNone() => preferred.Clear();

    private void AddMechanism(string mechanism)
    {
        if (clearsOnNextMechanism)
        {
            clearsOnNextMechanism = false;
            preferred.Clear();
        }

        preferred.Add(mechanism);
    }

    private void PreferDefault()
    {
        preferred.Clear();
        foreach (string mechanism in KnownMechanisms.Where(mechanism => mechanism != External))
        {
            preferred.Add(mechanism);
        }
    }
}
