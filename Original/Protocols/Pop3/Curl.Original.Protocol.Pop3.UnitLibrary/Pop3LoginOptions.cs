using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// Which way a POP3 session may log in, read from the login options (<c>--login-options</c>,
/// else the URL's <c>;</c> options) as curl 8.24.0's <c>pop3_parse_url_options</c> reads them.
/// </summary>
/// <param name="Method">The ways allowed.</param>
/// <param name="RequiredMechanism">
/// The SASL mechanism <c>AUTH=&lt;mech&gt;</c> named, in curl's case, when it is the only one named,
/// <c>*</c> for <c>AUTH=*</c> or when several are named, or <see langword="null" /> when no option named any.
/// </param>
/// <param name="AllowedMechanisms">The mechanisms several <c>AUTH=</c> options name, which curl accumulates; <see langword="null" /> otherwise.</param>
/// <remarks>
/// Measured with <c>Record-CurlExchange.ps1 -Pop3</c> (BL-548): keys and values are compared
/// case-insensitively (<c>auth=+apop</c> works); <c>AUTH=*</c> allows every way, as no
/// option does, but unlike no option also under <c>--oauth2-bearer</c> (BL-5880);
/// <c>AUTH=+APOP</c> allows only <c>APOP</c>; <c>AUTH=&lt;mech&gt;</c> allows only that SASL
/// mechanism; a mechanism curl does not know (<c>AUTH=USER</c>) or any other key
/// (<c>FOO=bar</c>) is exit 3 before a byte is sent. Several <c>AUTH=</c> options all count, as curl's <c>Curl_sasl_parse_url_auth_option</c> adds each
/// mechanism to the preferred set (BL-6793); <c>AUTH=+APOP</c> anywhere makes the way APOP, and so does any prefix of it
/// in any case, the empty <c>AUTH=</c> too (BL-6813). An empty entry other than one trailing <c>;</c> is exit 3.
/// </remarks>
internal sealed record Pop3LoginOptions(Pop3LoginMethod Method, string? RequiredMechanism, IReadOnlySet<string>? AllowedMechanisms = null)
{
    private const string AuthKey = "AUTH=";

    private const string ApopValue = "+APOP";

    /// <summary>The login options that allow every way, as no option does.</summary>
    public static readonly Pop3LoginOptions Any = new(Pop3LoginMethod.Any, null);

    /// <summary>
    /// Tells whether <paramref name="mechanism" /> is a SASL mechanism curl 8.24.0 knows, in
    /// any case (<c>SASL plain</c> measured as known in BL-810).
    /// </summary>
    /// <param name="mechanism">A mechanism name, such as one <c>CAPA</c> listed.</param>
    /// <returns><see langword="true" /> when curl knows it.</returns>
    public static bool IsKnownMechanism(string mechanism) => SaslMechanismPreference.IsKnownMechanism(mechanism);

    /// <summary>
    /// Tells whether the login options let the session use SASL <paramref name="mechanism" />: the one they name, or one of
    /// the several they name.
    /// </summary>
    /// <param name="mechanism">A SASL mechanism name, compared in any case.</param>
    /// <returns><see langword="true" /> when an <c>AUTH=</c> option named it.</returns>
    public bool Names(string mechanism) =>
        AllowedMechanisms?.Contains(mechanism) ?? mechanism.Equals(RequiredMechanism, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Reads <paramref name="options" />.
    /// </summary>
    /// <param name="options">The login options, such as <c>AUTH=PLAIN</c>, or <see langword="null" /> for none.</param>
    /// <param name="authSchemes">The schemes the auth options allow (<see cref="SaslMechanismPreference" />).</param>
    /// <returns>What they allow, or <see langword="null" /> when curl refuses them with exit 3.</returns>
    public static Pop3LoginOptions? Read(string? options, HttpAuthSchemes authSchemes = HttpAuthSchemes.Basic)
    {
        var preference = new SaslMechanismPreference(authSchemes);
        IReadOnlyList<string>? optionList = SaslMechanismPreference.SplitLoginOptions(options);
        if (optionList is null || !optionList.All(option => TryReadOption(option, preference)))
        {
            return null;
        }

        return optionList.Any(option => IsApop(option[AuthKey.Length..])) ? new Pop3LoginOptions(Pop3LoginMethod.Apop, null) : From(preference);
    }

    /// <summary>
    /// Tells whether <paramref name="value" /> selects APOP: curl checks <c>curl_strnequal(value, "+APOP", length)</c> after the
    /// SASL parse failed, so any prefix of <c>+APOP</c> in any case does, the empty value too, and <c>+APOPX</c> does not.
    /// Nothing curl accepts as a mechanism (or <c>*</c>) is such a prefix, so the order of the two checks does not matter.
    /// </summary>
    private static bool IsApop(string value) => ApopValue.StartsWith(value, StringComparison.OrdinalIgnoreCase);

    /// <summary>Reads one option into <paramref name="preference" />: <c>AUTH=+APOP</c> prefers no SASL mechanism, as curl does.</summary>
    private static bool TryReadOption(string option, SaslMechanismPreference preference)
    {
        if (!option.StartsWith(AuthKey, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!IsApop(option[AuthKey.Length..]))
        {
            return preference.TryAdd(option[AuthKey.Length..]);
        }

        preference.PreferNone();
        return true;
    }

    private static Pop3LoginOptions From(SaslMechanismPreference preference) =>
        !preference.OptionsGiven && !preference.AllowsLoginWithoutSasl
            ? new Pop3LoginOptions(Pop3LoginMethod.Sasl, preference.RequiredMechanism, preference.AllowedMechanisms)
            : FromOptions(preference);

    private static Pop3LoginOptions FromOptions(SaslMechanismPreference preference) =>
        preference.RequiredMechanism switch
        {
            null => Any,
            SaslMechanismPreference.AnyValue when preference.AllowedMechanisms is null => Any with { RequiredMechanism = SaslMechanismPreference.AnyValue },
            { } required => new Pop3LoginOptions(Pop3LoginMethod.Sasl, required, preference.AllowedMechanisms),
        };
}
