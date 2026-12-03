namespace Curl.Protocol.Abstractions;

/// <summary>
/// The authority of a URL, <c>user:password;options@host:port</c>, split and checked as
/// curl 8.21.0's <c>parse_authority</c> does.
/// </summary>
/// <param name="User">The user as written, or <see langword="null" /> when there is no <c>@</c>.</param>
/// <param name="Password">The password as written, or <see langword="null" />.</param>
/// <param name="Options">The login options as written, or <see langword="null" />.</param>
/// <param name="Host">The host as curl holds it; see <see cref="CurlUrl.Host" />.</param>
/// <param name="IdnHost">The host to resolve; see <see cref="CurlUrl.IdnHost" />.</param>
/// <param name="ZoneId">The IPv6 zone id, or <see langword="null" />.</param>
/// <param name="Port">The port written, or <see langword="null" /> when none was.</param>
internal sealed record CurlUrlAuthority(
    string? User,
    string? Password,
    string? Options,
    string Host,
    string IdnHost,
    string? ZoneId,
    int? Port)
{
    /// <summary>The authority of a <c>file</c> URL, which never has a host, a user or a port.</summary>
    public static readonly CurlUrlAuthority None = new(null, null, null, string.Empty, string.Empty, null, null);

    private const int MaximumPort = 65535;

    /// <summary>What <see cref="PortColon" /> returns for a <c>[</c> with no <c>]</c>.</summary>
    private const int UnclosedBracket = -2;

    /// <summary>What <see cref="PortColon" /> returns for a <c>]</c> followed by anything but <c>:</c>.</summary>
    private const int TextAfterBracket = -3;

    /// <summary>
    /// Parses an authority, rejecting what curl rejects.
    /// </summary>
    /// <param name="text">The authority: everything between the slashes after the scheme and the first <c>/</c>, <c>?</c> or <c>#</c>.</param>
    /// <param name="scheme">The scheme written, or <see langword="null" /> when the URL has none yet.</param>
    /// <param name="disallowUser">
    /// <see langword="true" /> to reject user information, even an empty user, before the host
    /// and port are checked, as curl's <c>CURLU_DISALLOW_USER</c> does.
    /// </param>
    /// <param name="refuseUnconvertibleName">
    /// <see langword="true" /> to reject a host name that cannot be converted to punycode, as a
    /// transfer does; <see langword="false" /> to keep it, as the URL API does (ADR-0734).
    /// </param>
    /// <param name="rejection">Why curl rejects the authority, or <see cref="CurlUrlRejection.None" />.</param>
    /// <returns>The authority, or <see langword="null" /> when curl rejects it.</returns>
    public static CurlUrlAuthority? Parse(
        string text,
        string? scheme,
        bool disallowUser,
        bool refuseUnconvertibleName,
        out CurlUrlRejection rejection)
    {
        int at = text.IndexOf('@');
        if (disallowUser && at >= 0)
        {
            rejection = CurlUrlRejection.UserNotAllowed;

            return null;
        }

        CurlUrlAuthority login = at < 0
            ? None
            : ParseLoginDetails(text[..at], CurlUrlScheme.HasLoginOptions(scheme));
        rejection = BlankLoginRejection(login);
        if (rejection != CurlUrlRejection.None)
        {
            return null;
        }

        CurlUrlAuthority? hostAndPort = ParseHostAndPort(text[(at + 1)..], scheme is not null, refuseUnconvertibleName, out rejection);
        if (hostAndPort is null)
        {
            return null;
        }

        return hostAndPort with { User = login.User, Password = login.Password, Options = login.Options };
    }

    /// <summary>
    /// Why curl 8.23.0 rejects a control character or a space in the user information, checked after the
    /// <c>--disallow-username-in-url</c> test and before the host and port: the user first
    /// (<see cref="CurlUrlRejection.BadUser" />), then the password (<see cref="CurlUrlRejection.BadPassword" />), then
    /// the login options (<see cref="CurlUrlRejection.MalformedInput" />, as measured for <c>imap://u;AUTH=a b@h/</c>).
    /// </summary>
    private static CurlUrlRejection BlankLoginRejection(CurlUrlAuthority login)
    {
        if (CurlUrlParser.HasBlank(login.User))
        {
            return CurlUrlRejection.BadUser;
        }

        if (CurlUrlParser.HasBlank(login.Password))
        {
            return CurlUrlRejection.BadPassword;
        }

        return CurlUrlParser.HasBlank(login.Options) ? CurlUrlRejection.MalformedInput : CurlUrlRejection.None;
    }

    /// <summary>
    /// Parses the host and port after the user information: the port split off, the host
    /// required and normalised. An empty host is <see cref="CurlUrlRejection.NoHost" /> even when the
    /// port is bad too, as curl 8.22.0's <c>parse_authority</c> replaces the port's error
    /// (<c>https://::1/</c>, lib1560).
    /// </summary>
    /// <returns>An authority with no user information, or <see langword="null" /> when curl rejects it.</returns>
    private static CurlUrlAuthority? ParseHostAndPort(
        string hostAndPort,
        bool hasScheme,
        bool refuseUnconvertibleName,
        out CurlUrlRejection rejection)
    {
        rejection = SplitPort(hostAndPort, hasScheme, out string host, out int? port);
        if (host.Length == 0)
        {
            rejection = CurlUrlRejection.NoHost;
        }

        if (rejection != CurlUrlRejection.None
            || !CurlUrlHost.TryNormalize(host, refuseUnconvertibleName, out string normalizedHost, out string idnHost, out string? zoneId, out rejection))
        {
            return null;
        }

        return None with { Host = normalizedHost, IdnHost = idnHost, ZoneId = zoneId, Port = port };
    }

    /// <summary>
    /// Splits user information as curl's <c>Curl_parse_login_details</c> does: the
    /// password starts at the first <c>:</c>, the options at the first <c>;</c> when the
    /// scheme has them, and each runs to the other separator or the end. The user is always
    /// there, possibly empty; an empty password is kept, but empty options are none, as curl
    /// 8.22.0 copies the options only when they have a length (unit1620: <c>:;</c>).
    /// </summary>
    /// <param name="login">The user information, everything before the <c>@</c>.</param>
    /// <param name="hasLoginOptions">Whether a <c>;</c> starts login options.</param>
    /// <returns>An authority holding only the user, password and options.</returns>
    internal static CurlUrlAuthority ParseLoginDetails(string login, bool hasLoginOptions)
    {
        int passwordSeparator = login.IndexOf(':');
        int optionsSeparator = hasLoginOptions ? login.IndexOf(';') : -1;

        string user = login[..FirstSeparator(passwordSeparator, optionsSeparator, login.Length)];
        string? password = PartAfter(login, passwordSeparator, optionsSeparator);
        string? options = PartAfter(login, optionsSeparator, passwordSeparator) is { Length: > 0 } written ? written : null;

        return None with { User = user, Password = password, Options = options };
    }

    private static int FirstSeparator(int first, int second, int length)
    {
        int end = length;
        if (first >= 0)
        {
            end = first;
        }

        if (second >= 0 && second < end)
        {
            end = second;
        }

        return end;
    }

    private static string? PartAfter(string login, int separator, int otherSeparator)
    {
        if (separator < 0)
        {
            return null;
        }

        int end = otherSeparator > separator ? otherSeparator : login.Length;

        return login[(separator + 1)..end];
    }

    /// <summary>
    /// Splits the port from the host as curl's <c>Curl_parse_port</c> does. A colon with
    /// nothing after it is ignored when the URL has a scheme and rejected when it has not.
    /// </summary>
    /// <param name="hostAndPort">The host and port, after any user information.</param>
    /// <param name="hasScheme">Whether the URL was written with a scheme.</param>
    /// <param name="host">The host, without the port.</param>
    /// <param name="port">The port written, or <see langword="null" /> when none was.</param>
    /// <returns>Why curl rejects the host and port, or <see cref="CurlUrlRejection.None" />.</returns>
    internal static CurlUrlRejection SplitPort(string hostAndPort, bool hasScheme, out string host, out int? port)
    {
        host = hostAndPort;
        port = null;

        int colon = PortColon(hostAndPort);
        if (colon == UnclosedBracket)
        {
            return CurlUrlRejection.BadIPv6;
        }

        if (colon == TextAfterBracket)
        {
            return CurlUrlRejection.BadPortNumber;
        }

        if (colon < 0)
        {
            return CurlUrlRejection.None;
        }

        host = hostAndPort[..colon];
        return CheckPort(hostAndPort[(colon + 1)..], hasScheme, out port);
    }

    /// <summary>
    /// Checks the text after the port's colon: empty is accepted only with a scheme, digits up to
    /// 65535 are the port, and anything else is rejected, as <see cref="BackslashEndsTheDigits" /> says.
    /// </summary>
    /// <returns>Why curl rejects the port, or <see cref="CurlUrlRejection.None" />.</returns>
    private static CurlUrlRejection CheckPort(string portText, bool hasScheme, out int? port)
    {
        port = null;
        bool accepted = portText.Length == 0 ? hasScheme : TryParsePort(portText, out port);
        if (accepted)
        {
            return CurlUrlRejection.None;
        }

        return BackslashEndsTheDigits(portText) ? CurlUrlRejection.Backslash : CurlUrlRejection.BadPortNumber;
    }

    /// <summary>
    /// Whether the first character of <paramref name="portText" /> that is not a digit is a
    /// backslash, where curl 8.22.0's <c>Curl_parse_port</c> answers <c>CURLUE_BACKSLASH</c>
    /// in place of <c>CURLUE_BAD_PORT_NUMBER</c> (lib1560: <c>http://hostname:1111\path</c>,
    /// and <c>http:\\hostname</c> read with no scheme).
    /// </summary>
    private static bool BackslashEndsTheDigits(string portText)
    {
        int end = portText.AsSpan().IndexOfAnyExceptInRange('0', '9');

        return end >= 0 && portText[end] == '\\';
    }

    /// <summary>
    /// Finds the colon before the port: -1 when there is none,
    /// <see cref="UnclosedBracket" /> when a bracketed IPv6 address is unclosed, and
    /// <see cref="TextAfterBracket" /> when one is followed by anything but a colon.
    /// </summary>
    private static int PortColon(string hostAndPort)
    {
        if (!hostAndPort.StartsWith('['))
        {
            return hostAndPort.IndexOf(':');
        }

        int close = hostAndPort.IndexOf(']');
        if (close < 0)
        {
            return UnclosedBracket;
        }

        int afterClose = close + 1;
        if (afterClose == hostAndPort.Length)
        {
            return -1;
        }

        return hostAndPort[afterClose] == ':' ? afterClose : TextAfterBracket;
    }

    private static bool TryParsePort(string text, out int? port)
    {
        port = null;
        int value = 0;
        foreach (char character in text)
        {
            if (!char.IsAsciiDigit(character))
            {
                return false;
            }

            value = (value * 10) + (character - '0');
            if (value > MaximumPort)
            {
                return false;
            }
        }

        port = value;

        return true;
    }
}
