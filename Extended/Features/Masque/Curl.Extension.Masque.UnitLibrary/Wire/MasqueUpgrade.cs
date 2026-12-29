using System.Globalization;
using System.Text;
using Curl.Extension.Abstractions;

namespace Curl.Extension.Masque.Wire;

/// <summary>
/// The HTTP/1.1 upgrade that opens a MASQUE tunnel: the request of RFC 9298 section 3.2 and
/// RFC 9484 section 4.5, and the check of the reply of RFC 9298 section 3.3 and RFC 9484
/// section 4.6.
/// </summary>
internal static class MasqueUpgrade
{
    /// <summary>The field the login goes in at first, which a 401 asks for (RFC 9110 section 11.6.2).</summary>
    public const string AuthorizationField = "Authorization";

    /// <summary>The field a 407 asks for the login in (RFC 9110 section 11.7.2).</summary>
    public const string ProxyAuthorizationField = "Proxy-Authorization";

    /// <summary>
    /// Gets the upgrade token for a tunnel kind.
    /// </summary>
    /// <param name="kind">The tunnel kind.</param>
    /// <returns><c>connect-udp</c> or <c>connect-ip</c>.</returns>
    public static string UpgradeToken(MasqueTunnelKind kind) => kind == MasqueTunnelKind.ConnectUdp ? "connect-udp" : "connect-ip";

    /// <summary>
    /// Builds the upgrade request: <c>GET</c> in absolute form, as the RFCs' examples send it,
    /// with <c>Host</c>, <c>Connection: Upgrade</c>, <c>Upgrade</c> and <c>Capsule-Protocol: ?1</c>.
    /// A user name and password in the URI are left out of the request line (RFC 9110 section 4.2.4)
    /// and sent with the Basic scheme in the header <paramref name="loginField" /> names instead.
    /// </summary>
    /// <param name="target">The expanded URI template.</param>
    /// <param name="kind">The tunnel kind.</param>
    /// <param name="loginField"><see cref="AuthorizationField" /> or <see cref="ProxyAuthorizationField" />.</param>
    /// <returns>The request's bytes, the empty line included.</returns>
    public static byte[] BuildRequest(Uri target, MasqueTunnelKind kind, string loginField = AuthorizationField)
    {
        var requestTarget = target.GetComponents(UriComponents.SchemeAndServer | UriComponents.PathAndQuery, UriFormat.UriEscaped);
        var request = string.Create(
            CultureInfo.InvariantCulture,
            $"GET {requestTarget} HTTP/1.1\r\nHost: {target.Authority}\r\n{LoginHeader(loginField, target.UserInfo)}Connection: Upgrade\r\nUpgrade: {UpgradeToken(kind)}\r\nCapsule-Protocol: ?1\r\n\r\n");
        return Encoding.ASCII.GetBytes(request);
    }

    /// <summary>
    /// Checks the proxy's reply head: the tunnel opens only on <c>101</c> with the tunnel's
    /// <c>Upgrade</c> token and <c>Connection: Upgrade</c>.
    /// </summary>
    /// <param name="head">The status line and header lines, separated by CRLF.</param>
    /// <param name="kind">The tunnel kind asked for.</param>
    /// <exception cref="MasqueException">The proxy refused the upgrade (with its status) or answered 101 without the headers it must send.</exception>
    public static void CheckReply(string head, MasqueTunnelKind kind)
    {
        var token = UpgradeToken(kind);
        var lines = head.Split("\r\n");
        var status = ParseStatus(lines[0]);
        if (status != 101)
        {
            throw new MasqueException($"MASQUE proxy refused the {token} upgrade with status {status}", status);
        }

        if (!HasHeaderToken(lines, "Upgrade", token) || !HasHeaderToken(lines, "Connection", "Upgrade"))
        {
            throw new MasqueException($"MASQUE proxy answered 101 without Upgrade: {token} and Connection: Upgrade", status);
        }
    }

    /// <summary>
    /// Whether the reply is a 407 whose <c>Proxy-Authenticate</c> offers the Basic scheme, so that the upgrade is
    /// worth sending again with the login in <see cref="ProxyAuthorizationField" />.
    /// </summary>
    /// <param name="head">The status line and header lines, separated by CRLF.</param>
    /// <returns><see langword="true" /> for such a 407.</returns>
    /// <exception cref="MasqueException">The status line is malformed.</exception>
    public static bool AsksForBasicProxyLogin(string head)
    {
        var lines = head.Split("\r\n");
        return ParseStatus(lines[0]) == 407
            && HeaderValues(lines, "Proxy-Authenticate").SelectMany(SplitOutsideQuotes).Any(IsBasicChallenge);
    }

    // Whether one comma-separated part of a challenge list starts a Basic challenge.
    private static bool IsBasicChallenge(string part)
    {
        var challenge = part.Trim();
        return challenge.Equals("Basic", StringComparison.OrdinalIgnoreCase)
            || challenge.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase);
    }

    // Splits at the commas that are not inside a quoted string, so a realm cannot offer a scheme.
    private static List<string> SplitOutsideQuotes(string value)
    {
        var parts = new List<string>();
        var start = 0;
        var quoted = false;
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] == '"')
            {
                quoted = !quoted;
            }
            else if (value[i] == ',' && !quoted)
            {
                parts.Add(value[start..i]);
                start = i + 1;
            }
        }

        parts.Add(value[start..]);
        return parts;
    }

    // The values of every header line named name, ignoring case.
    private static IEnumerable<string> HeaderValues(string[] lines, string name) =>
        lines.Skip(1)
            .Select(line => line.Split(':', 2))
            .Where(field => field.Length == 2 && field[0].Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
            .Select(field => field[1]);

    // The Basic header line for a URI's percent-encoded user name and password, or nothing without one.
    // A user name alone gets an empty password, as curl's -u does.
    private static string LoginHeader(string field, string userInfo)
    {
        if (userInfo.Length == 0)
        {
            return string.Empty;
        }

        var credentials = Uri.UnescapeDataString(userInfo.Contains(':', StringComparison.Ordinal) ? userInfo : userInfo + ":");
        return $"{field}: Basic {Convert.ToBase64String(Encoding.UTF8.GetBytes(credentials))}\r\n";
    }

    private static int ParseStatus(string statusLine)
    {
        var parts = statusLine.Split(' ', 3);
        if (parts.Length < 2 || !parts[0].StartsWith("HTTP/1.", StringComparison.Ordinal) || parts[1].Length != 3
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var status))
        {
            throw new MasqueException($"MASQUE proxy sent a malformed status line: {ServerTextEscaping.EscapeControlCharacters(statusLine)}");
        }

        return status;
    }

    // Whether a header named name lists token among its comma-separated values, ignoring case.
    private static bool HasHeaderToken(string[] lines, string name, string token) =>
        HeaderValues(lines, name)
            .SelectMany(value => value.Split(','))
            .Any(value => value.Trim().Equals(token, StringComparison.OrdinalIgnoreCase));
}
