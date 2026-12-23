using System.Text;

namespace Curl.Extended.Protocol.OciRegistry.Auth;

/// <summary>
/// Parses a <c>WWW-Authenticate</c> value into an <see cref="OciBearerChallenge"/>: the first <c>Bearer</c> challenge of
/// its challenge list and that challenge's auth-params (RFC 9110 §11.2, §11.3, §11.6.1), each a token or a quoted string
/// that may hold commas and backslash escapes.
/// </summary>
public static class OciBearerChallengeParser
{
    private const string BearerScheme = "Bearer";

    /// <summary>Parses <paramref name="value"/>.</summary>
    /// <param name="value">The <c>WWW-Authenticate</c> field value, or <see langword="null"/> when the response has none.</param>
    /// <returns>
    /// The challenge, or <see langword="null"/> when the value is missing, offers no <c>Bearer</c> challenge, or that
    /// challenge breaks the auth-param syntax or has no <c>realm</c>.
    /// </returns>
    public static OciBearerChallenge? Parse(string? value)
    {
        var text = value?.Trim(' ', '\t') ?? string.Empty;
        var scheme = FindBearerScheme(text);
        if (scheme < 0)
        {
            return null;
        }

        var parameters = ParseParameters(text, scheme + BearerScheme.Length);
        return parameters is not null && parameters.TryGetValue("realm", out var realm)
            ? new OciBearerChallenge(realm, parameters.GetValueOrDefault("service"), parameters.GetValueOrDefault("scope"))
            : null;
    }

    // A challenge starts the value or follows a comma outside a quoted string (RFC 9110 §11.6.1, "#challenge").
    private static int FindBearerScheme(string text)
    {
        var position = SkipAny(text, 0, " \t,");
        while (position < text.Length && !IsBearerScheme(text, position))
        {
            position = NextListElement(text, position);
        }

        return position < text.Length ? position : -1;
    }

    // The scheme is case-insensitive (RFC 9110 §11.1) and ends at whitespace, a comma or the end of the value.
    private static bool IsBearerScheme(string text, int position)
    {
        var end = position + BearerScheme.Length;
        return text.AsSpan(position).StartsWith(BearerScheme, StringComparison.OrdinalIgnoreCase)
            && (end == text.Length || text[end] is ' ' or '\t' or ',');
    }

    private static int NextListElement(string text, int position)
    {
        while (position < text.Length && text[position] != ',')
        {
            position = text[position] == '"' ? ReadQuotedString(text, position + 1).End : position + 1;
        }

        return SkipAny(text, position, " \t,");
    }

    // auth-param = token BWS "=" BWS ( token / quoted-string ), separated by commas; names are case-insensitive and the first wins.
    // A token without "=" after a parameter is the next challenge's scheme, which ends this one.
    private static Dictionary<string, string>? ParseParameters(string text, int position)
    {
        var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (position = SkipAny(text, position, " \t,"); position < text.Length; position = SkipAny(text, position, " \t,"))
        {
            var nameEnd = FindAny(text, position, " \t,=");
            var name = text[position..nameEnd];
            var equals = SkipAny(text, nameEnd, " \t");
            if (!IsParameter(text, name, equals))
            {
                return name.Length > 0 && parameters.Count > 0 ? parameters : null;
            }

            (var parameterValue, position) = ReadValue(text, SkipAny(text, equals + 1, " \t"));
            if (parameterValue is null)
            {
                return null;
            }

            parameters.TryAdd(name, parameterValue);
        }

        return parameters;
    }

    private static bool IsParameter(string text, string name, int equals) =>
        name.Length > 0 && equals < text.Length && text[equals] == '=';

    private static int SkipAny(string text, int position, string skipped)
    {
        while (position < text.Length && skipped.Contains(text[position], StringComparison.Ordinal))
        {
            position++;
        }

        return position;
    }

    private static int FindAny(string text, int position, string sought)
    {
        while (position < text.Length && !sought.Contains(text[position], StringComparison.Ordinal))
        {
            position++;
        }

        return position;
    }

    private static (string? Value, int End) ReadValue(string text, int position) =>
        position < text.Length && text[position] == '"' ? ReadQuotedString(text, position + 1) : ReadToken(text, position);

    private static (string? Value, int End) ReadToken(string text, int position)
    {
        var end = text.IndexOf(',', position);
        end = end < 0 ? text.Length : end;
        return (text[position..end].Trim(' ', '\t'), end);
    }

    // RFC 9110 §5.6.4: a backslash quotes the character after it; an unclosed quoted string breaks the syntax.
    private static (string? Value, int End) ReadQuotedString(string text, int position)
    {
        var value = new StringBuilder();
        for (; position < text.Length; position++)
        {
            var character = text[position];
            if (character == '"')
            {
                return (value.ToString(), position + 1);
            }

            if (character == '\\' && position + 1 < text.Length)
            {
                character = text[++position];
            }

            value.Append(character);
        }

        return (null, position);
    }
}
