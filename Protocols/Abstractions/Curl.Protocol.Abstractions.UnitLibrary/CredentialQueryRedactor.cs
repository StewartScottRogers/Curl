using System.Buffers;
using System.Text;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// Puts <see cref="RedactedValue" /> in place of the value of each credential parameter of a URL, relative
/// reference or line of text before a diagnostic log, HAR archive, recording or span writes it (ADR-0222
/// decision 7, ADR-1689).
/// </summary>
/// <remarks>
/// A parameter is <c>name=value</c> after a <c>?</c>, <c>&amp;</c>, <c>;</c> or <c>#</c>, so query, matrix and
/// fragment parameters are all read. Its name is percent-decoded and compared by its ASCII letters and digits alone,
/// without regard to case. A value that percent-decodes to a URL holding a credential parameter is replaced too.
/// </remarks>
public static class CredentialQueryRedactor
{
    /// <summary>What a credential parameter's value is written as.</summary>
    public const string RedactedValue = "REDACTED";

    private static readonly SearchValues<char> ParameterStarts = SearchValues.Create("?&;#");

    private static readonly SearchValues<char> NameEnds = SearchValues.Create("=?&;# \t\r\n<>\"");

    // In one URL a credential's value runs to the next "&" or the fragment: a ";" or "?" inside it is part of it.
    private static readonly SearchValues<char> ValueEndsInReference = SearchValues.Create("&#");

    // In a line of text the value also ends where the URL does, at the first character no URL holds unencoded.
    private static readonly SearchValues<char> ValueEndsInText = SearchValues.Create("&# \t\r\n<>\"");

    /// <summary>A name holding one of these words is a credential: <c>private_token</c>, <c>client_assertion</c>, <c>jsessionid</c>.</summary>
    private static readonly string[] CredentialWords =
    [
        "token", "secret", "passw", "passphrase", "passcode", "signature", "credential", "session", "sessid", "assertion",
        "verifier", "jwt", "bearer", "authorization", "apikey", "accesskey",
    ];

    /// <summary>
    /// A name ending in one of these words is a credential: <c>subscription-key</c>, <c>x-functions-key</c>,
    /// <c>oauth</c>, <c>user_pwd</c>. <c>keyword</c>, <c>author</c> and <c>authority</c> do not end in one.
    /// </summary>
    private static readonly string[] CredentialEndings = ["key", "auth", "pwd"];

    /// <summary>Names too short or too common inside other words to match except as the whole name.</summary>
    private static readonly HashSet<string> CredentialNames =
        ["code", "authcode", "devicecode", "pass", "sig", "apisig", "hmac", "otp", "ticket", "samlresponse"];

    /// <summary>Names holding a credential word that carry none: pagination cursors, a count, a token's kind, a signing algorithm.</summary>
    private static readonly HashSet<string> HarmlessNames =
        ["pagetoken", "nextpagetoken", "nexttoken", "continuationtoken", "maxtokens", "tokentype", "signaturemethod", "signatureversion"];

    /// <summary>
    /// Gives <paramref name="reference" /> with the value of each credential parameter replaced by
    /// <see cref="RedactedValue" />, every name and every other byte kept.
    /// </summary>
    /// <param name="reference">One absolute URL or relative reference.</param>
    /// <returns>The reference with no credential values.</returns>
    public static string Redacted(string reference) => WithValuesRedacted(reference, ValueEndsInReference);

    /// <summary>
    /// As <see cref="Redacted" />, for text that may hold URLs among other words: a value also ends at white space,
    /// <c>&lt;</c>, <c>&gt;</c> or <c>"</c>.
    /// </summary>
    /// <param name="text">A log line, header value or error message.</param>
    /// <returns>The text with no credential values in its URLs.</returns>
    public static string RedactedInText(string text) => WithValuesRedacted(text, ValueEndsInText);

    /// <summary>
    /// As <see cref="Redacted" />, for an <c>application/x-www-form-urlencoded</c> body: a field ends only at the next
    /// <c>&amp;</c>, so a <c>#</c>, <c>;</c> or <c>?</c> inside a secret is redacted with it.
    /// </summary>
    /// <param name="body">The body as sent.</param>
    /// <returns>The body with no credential field values.</returns>
    public static string RedactedInForm(string body) => string.Join('&', body.Split('&').Select(RedactedFormField));

    private static string RedactedFormField(string field)
    {
        int valueStart = field.IndexOf('=') + 1;
        return valueStart > 0 && (IsCredentialName(field[..(valueStart - 1)]) || HoldsEncodedCredential(field, valueStart))
            ? field[..valueStart] + RedactedValue
            : field;
    }

    private static string WithValuesRedacted(string text, SearchValues<char> valueEnds)
    {
        StringBuilder redacted = new();
        int copied = 0;
        int position = 0;
        while (TryFindParameter(text, position, out int nameStart, out int equals))
        {
            position = equals + 1;
            if (IsCredentialName(text[nameStart..equals]) || HoldsEncodedCredential(text, position))
            {
                redacted.Append(text, copied, position - copied).Append(RedactedValue);
                position = IndexOrEnd(text, position, valueEnds);
                copied = position;
            }
        }

        return copied == 0 ? text : redacted.Append(text, copied, text.Length - copied).ToString();
    }

    // Finds the next "name=" after a parameter start, giving where the name begins and where its "=" is.
    private static bool TryFindParameter(string text, int from, out int nameStart, out int equals)
    {
        int position = from;
        while (position < text.Length)
        {
            nameStart = IndexOrEnd(text, position, ParameterStarts) + 1;
            equals = nameStart < text.Length ? IndexOrEnd(text, nameStart, NameEnds) : text.Length;
            if (equals < text.Length && text[equals] == '=')
            {
                return true;
            }

            position = nameStart;
        }

        nameStart = 0;
        equals = 0;
        return false;
    }

    private static int IndexOrEnd(string text, int from, SearchValues<char> characters)
    {
        int found = text.AsSpan(from).IndexOfAny(characters);
        return found < 0 ? text.Length : from + found;
    }

    // A nested URL, such as next=%2Fcb%3Ftoken%3Dx, hides its parameters inside one value; it is decoded once.
    private static bool HoldsEncodedCredential(string text, int valueStart)
    {
        string value = text[valueStart..IndexOrEnd(text, valueStart, ParameterStarts)];
        if (!value.Contains('%'))
        {
            return false;
        }

        string decoded = Uri.UnescapeDataString(value);
        int position = 0;
        while (TryFindParameter(decoded, position, out int nameStart, out int equals))
        {
            if (IsCredentialName(decoded[nameStart..equals]))
            {
                return true;
            }

            position = equals + 1;
        }

        return false;
    }

    /// <summary>Whether a parameter, form field or header field of this name carries a credential (ADR-1689).</summary>
    /// <param name="name">The name; percent-decoded and compared by its ASCII letters and digits, in any case.</param>
    /// <returns><see langword="true" /> for a credential's name.</returns>
    public static bool IsCredentialName(string name)
    {
        string key = ComparisonKey(name);
        return !HarmlessNames.Contains(key) && (CredentialNames.Contains(key) || HasCredentialWord(key));
    }

    private static bool HasCredentialWord(string key) =>
        CredentialWords.Any(word => key.Contains(word, StringComparison.Ordinal))
        || CredentialEndings.Any(ending => key.EndsWith(ending, StringComparison.Ordinal));

    // Percent-decoded, lower case, ASCII letters and digits only: "Access%5FToken", "access.token" and "accessToken" are one key.
    private static string ComparisonKey(string name)
    {
        StringBuilder key = new(name.Length);
        foreach (char character in Uri.UnescapeDataString(name))
        {
            if (char.IsAsciiLetterOrDigit(character))
            {
                key.Append(char.ToLowerInvariant(character));
            }
        }

        return key.ToString();
    }
}
