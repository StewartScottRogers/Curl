namespace Curl.Extended.Protocol.Syslog.Url;

/// <summary>
/// What RFC 5424 section 6.3 allows as STRUCTURED-DATA: NILVALUE, or elements <c>[id name="value" ...]</c> with no
/// SD-ID given twice. An SD-ID or PARAM-NAME is 1 to 32 printable US-ASCII characters other than <c>=</c>, <c>]</c> and
/// <c>"</c>; in a value, <c>"</c>, <c>\</c> and <c>]</c> are each escaped with a <c>\</c>. Whether an SD-ID is
/// registered, or an enterprise number follows its <c>@</c>, is not checked (ADR-1971).
/// </summary>
internal sealed class SyslogStructuredData
{
    private const int MaximumNameLength = 32;

    private readonly HashSet<string> identifiers = new(StringComparer.Ordinal);
    private readonly string text;
    private int position;

    private SyslogStructuredData(string text) => this.text = text;

    /// <summary>Says whether <paramref name="value" /> is STRUCTURED-DATA.</summary>
    public static bool IsValid(string value) => value == SyslogSyntax.Nil || new SyslogStructuredData(value).IsElements();

    private bool IsElements()
    {
        do
        {
            if (!TakeElement())
            {
                return false;
            }
        }
        while (position < text.Length);

        return true;
    }

    private bool TakeElement()
    {
        if (!Take('[') || TakeName() is not { } identifier || !identifiers.Add(identifier))
        {
            return false;
        }

        while (Take(' '))
        {
            if (!TakeParameter())
            {
                return false;
            }
        }

        return Take(']');
    }

    private bool TakeParameter() => TakeName() is not null && Take('=') && Take('"') && TakeValueAndQuote();

    private bool TakeValueAndQuote()
    {
        while (position < text.Length)
        {
            char next = text[position++];
            if (next == '"')
            {
                return true;
            }

            if (next == ']' || (next == '\\' && !TakeEscaped()))
            {
                return false;
            }
        }

        return false;
    }

    private bool TakeEscaped() => Take('"') || Take('\\') || Take(']');

    /// <summary>Takes an SD-NAME, or gives <see langword="null" /> when none of 1 to 32 characters is here.</summary>
    private string? TakeName()
    {
        int start = position;
        while (position < text.Length && IsNameCharacter(text[position]))
        {
            position++;
        }

        int length = position - start;
        return length is >= 1 and <= MaximumNameLength ? text.Substring(start, length) : null;
    }

    private static bool IsNameCharacter(char character) =>
        char.IsBetween(character, '!', '~') && character is not ('=' or ']' or '"');

    private bool Take(char expected)
    {
        bool found = position < text.Length && text[position] == expected;
        if (found)
        {
            position++;
        }

        return found;
    }
}
