namespace Curl.Protocol.Abstractions;

/// <summary>
/// The SASL mechanisms the <c>AUTH=</c> login options prefer, accumulated one option at a time as curl 8.24.0's
/// <c>Curl_sasl_parse_url_auth_option</c> (<c>lib/curl_sasl.c</c>) accumulates its <c>prefmech</c> set, which POP3 and
/// SMTP read from <c>pop3_parse_url_options</c> and <c>smtp_parse_url_options</c>.
/// </summary>
/// <remarks>
/// Before any option the preferred set comes from the auth schemes, as curl's <c>Curl_sasl_init</c> takes it from
/// <c>CURLOPT_HTTPAUTH</c>: Basic is PLAIN and LOGIN, <c>--digest</c> DIGEST-MD5, <c>--ntlm</c> NTLM,
/// <c>--negotiate</c> GSSAPI and a bearer token OAUTHBEARER and XOAUTH2. Basic alone, the default, and schemes that name
/// none of these prefer every mechanism but EXTERNAL (<c>SASL_AUTH_DEFAULT</c>). Anything but Basic alone also rules out
/// logging in without SASL (measured, curl 8.24.0, BL-7465). The first <c>AUTH=&lt;mech&gt;</c> replaces the set.
/// <c>AUTH=*</c> sets
/// that default set again and ends the first-mechanism reset. The first <c>AUTH=&lt;mech&gt;</c> clears the set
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

    /// <summary>The mechanisms each auth scheme prefers; NTLM is preferred under <c>--ntlm</c> though no <c>AUTH=</c> names it here.</summary>
    private static readonly (HttpAuthSchemes Scheme, string[] Mechanisms)[] MechanismsByScheme =
    [
        (HttpAuthSchemes.Basic, ["PLAIN", "LOGIN"]),
        (HttpAuthSchemes.Digest, ["DIGEST-MD5"]),
        (HttpAuthSchemes.Ntlm, ["NTLM"]),
        (HttpAuthSchemes.Negotiate, ["GSSAPI"]),
        (HttpAuthSchemes.Bearer, ["OAUTHBEARER", "XOAUTH2"]),
    ];

    private readonly HashSet<string> preferred = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether the next <c>AUTH=&lt;mech&gt;</c> clears the preferred set first, as curl's <c>resetprefs</c>.</summary>
    private bool clearsOnNextMechanism = true;

    /// <summary>Initializes a new instance of the <see cref="SaslMechanismPreference" /> class preferring the mechanisms of <paramref name="authSchemes" />.</summary>
    /// <param name="authSchemes">The schemes the auth options allow.</param>
    public SaslMechanismPreference(HttpAuthSchemes authSchemes = HttpAuthSchemes.Basic)
    {
        AllowsLoginWithoutSasl = authSchemes == HttpAuthSchemes.Basic;
        PreferDefault();
        if (!AllowsLoginWithoutSasl)
        {
            PreferMechanismsOf(authSchemes);
        }
    }

    /// <summary>Gives the auth schemes a transfer's mail login is limited by: its auth options', or Basic without any.</summary>
    /// <param name="context">The transfer.</param>
    /// <returns>The schemes.</returns>
    public static HttpAuthSchemes SchemesOf(ITransferContext context) => context.Http?.AuthSchemes ?? HttpAuthSchemes.Basic;

    /// <summary>Gets a value indicating whether, with no <c>AUTH=</c> option, the session may log in without SASL: under Basic alone.</summary>
    public bool AllowsLoginWithoutSasl { get; }

    /// <summary>Gets a value indicating whether the preferred mechanisms are curl's default set.</summary>
    public bool PrefersDefaultMechanisms => preferred.SetEquals(KnownMechanisms.Where(mechanism => mechanism != External));

    /// <summary>Gets the mechanisms preferred so far, compared in any case.</summary>
    public IReadOnlySet<string> Preferred => preferred;

    /// <summary>Gets a value indicating whether an <c>AUTH=</c> option has been read.</summary>
    public bool OptionsGiven { get; private set; }

    /// <summary>Gets the <see cref="SaslRequest.RequiredMechanism" /> given: <see langword="null" /> without options and the default set, the mechanism when it is the only one preferred, otherwise <c>*</c>.</summary>
    public string? RequiredMechanism =>
        !OptionsGiven && PrefersDefaultMechanisms ? null
        : preferred.Count == 1 ? preferred.Single()
        : AnyValue;

    /// <summary>Gets the <see cref="SaslRequest.AllowedMechanisms" /> given: the preferred set when it names several mechanisms and is not the default, otherwise <see langword="null" />.</summary>
    public IReadOnlySet<string>? AllowedMechanisms => preferred.Count > 1 && !PrefersDefaultMechanisms ? preferred : null;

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

    private void PreferMechanismsOf(HttpAuthSchemes authSchemes)
    {
        string[] named = [.. MechanismsByScheme.Where(entry => authSchemes.HasFlag(entry.Scheme)).SelectMany(entry => entry.Mechanisms)];
        if (named.Length > 0)
        {
            preferred.Clear();
            preferred.UnionWith(named);
        }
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
