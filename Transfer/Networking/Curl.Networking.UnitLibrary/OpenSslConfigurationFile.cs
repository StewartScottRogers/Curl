using System.Text;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The sections of an <c>openssl.cnf</c>, read as OpenSSL 3.5's <c>CONF</c> reads them (ADR-1879): <c>[section]</c> and
/// <c>name = value</c> lines, <c>#</c> comments, quotes, <c>\</c> escapes and continued lines, <c>$name</c>,
/// <c>${section::name}</c> and <c>${ENV::NAME}</c>, and <c>.include</c> of a file or of a directory's <c>.cnf</c> and
/// <c>.conf</c> files. <c>.pragma</c> lines are passed over.
/// </summary>
internal sealed class OpenSslConfigurationFile
{
    internal const string DefaultSection = "default";

    private const string EnvironmentSection = "ENV";
    private const string IncludeDirective = ".include";
    private const string PragmaDirective = ".pragma";
    private const string SectionSeparator = "::";
    private const string NamePunctuation = "_!.%&*+,/;?@^~|-:";
    private const int DeepestInclude = 16;

    // What stands for no open quote and no open bracket.
    private const char None = '\0';

    private const string EscapeLetters = "rnbt";
    private const string EscapedCharacters = "\r\n\b\t";

    private readonly Dictionary<string, List<(string Name, string Value)>> _sections = new(StringComparer.Ordinal) { [DefaultSection] = [] };
    private readonly Func<string, string?> _environment;
    private string _currentSection = DefaultSection;

    private OpenSslConfigurationFile(Func<string, string?> environment) => _environment = environment;

    /// <summary>Reads a file and what it includes.</summary>
    /// <param name="path">The file; one that cannot be read holds nothing, as OpenSSL takes a missing one.</param>
    /// <param name="environment">Reads an environment variable: <c>OPENSSL_CONF_INCLUDE</c>, and those the file names.</param>
    /// <returns>The sections, or <see langword="null" /> when a line does not parse, for which OpenSSL drops the whole file.</returns>
    internal static OpenSslConfigurationFile? Read(string path, Func<string, string?> environment)
    {
        OpenSslConfigurationFile file = new(environment);
        return file.TakesFile(path, depth: 0) ? file : null;
    }

    /// <summary>Gets a section's entries in order; a repeated name keeps only its last value.</summary>
    /// <param name="section">The section's name.</param>
    /// <returns>The entries, or <see langword="null" /> when there is no such section.</returns>
    internal IReadOnlyList<(string Name, string Value)>? Section(string section) => _sections.GetValueOrDefault(section);

    /// <summary>Gets a value, as <c>NCONF_get_string</c> finds it: in the section, else in the default one.</summary>
    /// <param name="section">The section's name; <c>ENV</c> is the environment.</param>
    /// <param name="name">The value's name.</param>
    /// <returns>The value, or <see langword="null" />.</returns>
    internal string? Value(string section, string name) =>
        ValueIn(section, name)
        ?? (section == EnvironmentSection ? _environment(name) : null)
        ?? ValueIn(DefaultSection, name);

    private string? ValueIn(string section, string name) =>
        _sections.TryGetValue(section, out var entries) ? entries.Find(entry => entry.Name == name).Value : null;

    private bool TakesFile(string path, int depth) =>
        depth <= DeepestInclude && LogicalLines(ReadLinesOrNone(path)).All(line => TakesLine(line, depth));

    private static string[] ReadLinesOrNone(string path)
    {
        try
        {
            return PathAsGivenFiles.ForProcess.ReadAllLines(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return [];
        }
    }

    // A line that ends in a backslash that is not itself escaped goes on in the next.
    private static IEnumerable<string> LogicalLines(string[] lines)
    {
        StringBuilder joined = new();
        foreach (string line in lines)
        {
            if (IsContinued(line))
            {
                joined.Append(line, 0, line.Length - 1);
                continue;
            }

            yield return joined.Append(line).ToString();
            joined.Clear();
        }

        yield return joined.ToString();
    }

    private static bool IsContinued(string line) => (line.Length - line.TrimEnd('\\').Length) % 2 == 1;

    private bool TakesLine(string line, int depth)
    {
        string text = WithoutComment(line).Trim();
        if (text.Length == 0 || text.StartsWith(PragmaDirective, StringComparison.Ordinal))
        {
            return true;
        }

        return text[0] == '[' ? TakesSection(text)
            : IsInclude(text) ? TakesInclude(text[IncludeDirective.Length..], depth)
            : TakesAssignment(text);
    }

    // The line up to a '#' that is neither quoted nor escaped.
    private static string WithoutComment(string line)
    {
        char openQuote = None;
        for (int position = 0; position < line.Length; position++)
        {
            char character = line[position];
            if (character == '#' && openQuote == None)
            {
                return line[..position];
            }

            openQuote = OpenQuoteAfter(openQuote, character);
            position += character == '\\' ? 1 : 0;
        }

        return line;
    }

    private static char OpenQuoteAfter(char openQuote, char character) =>
        character == openQuote ? None
            : openQuote == None && IsQuote(character) ? character
            : openQuote;

    private static bool IsQuote(char character) => character is '"' or '\'' or '`';

    private bool TakesSection(string text)
    {
        int end = text.IndexOf(']');
        if (end < 0)
        {
            return false;
        }

        _currentSection = text[1..end].Trim();
        _sections.TryAdd(_currentSection, []);
        return true;
    }

    private static bool IsInclude(string text) =>
        text.StartsWith(IncludeDirective, StringComparison.Ordinal)
        && text.Length > IncludeDirective.Length
        && (text[IncludeDirective.Length] == '=' || char.IsWhiteSpace(text[IncludeDirective.Length]));

    private bool TakesInclude(string rest, int depth)
    {
        string named = rest.TrimStart();
        if (Expanded(named.StartsWith('=') ? named[1..].TrimStart() : named) is not { } path)
        {
            return false;
        }

        if (_environment("OPENSSL_CONF_INCLUDE") is { } directory && !Path.IsPathRooted(path))
        {
            path = Path.Combine(directory, path);
        }

        return FilesNamedBy(path).All(file => TakesFile(file, depth + 1));
    }

    private static IEnumerable<string> FilesNamedBy(string path) =>
        PathAsGivenFiles.ForProcess.DirectoryExists(path)
            ? ServerCertificateVerification.ListFilesOrNothing(path).Where(file => Path.GetExtension(file) is ".cnf" or ".conf").Order(StringComparer.Ordinal)
            : [path];

    private bool TakesAssignment(string text)
    {
        int equals = text.IndexOf('=');
        if (equals < 0)
        {
            return false;
        }

        string name = text[..equals].TrimEnd();
        if (!name.All(character => char.IsAsciiLetterOrDigit(character) || NamePunctuation.Contains(character))
            || Expanded(text[(equals + 1)..].TrimStart()) is not { } value)
        {
            return false;
        }

        int separator = name.IndexOf(SectionSeparator, StringComparison.Ordinal);
        if (separator < 0)
        {
            Keep(_currentSection, name, value);
        }
        else
        {
            Keep(name[..separator], name[(separator + SectionSeparator.Length)..], value);
        }

        return true;
    }

    private void Keep(string section, string name, string value)
    {
        _sections.TryAdd(section, []);
        var entries = _sections[section];
        entries.RemoveAll(entry => entry.Name == name);
        entries.Add((name, value));
    }

    // The value with its quotes and escapes taken off and its variables filled in; null when a variable has no value.
    private string? Expanded(string value)
    {
        StringBuilder expanded = new();
        for (int position = 0; position < value.Length;)
        {
            char character = value[position++];
            if (IsQuote(character))
            {
                position = AppendQuoted(expanded, value, position, character);
            }
            else if (character == '\\')
            {
                position = AppendEscaped(expanded, value, position);
            }
            else if (character != '$')
            {
                expanded.Append(character);
            }
            else if (TakeVariable(value, ref position) is { } variable)
            {
                expanded.Append(variable);
            }
            else
            {
                return null;
            }
        }

        return expanded.ToString();
    }

    private static int AppendQuoted(StringBuilder expanded, string value, int position, char quote)
    {
        while (position < value.Length && value[position] != quote)
        {
            position = value[position] == '\\'
                ? AppendEscaped(expanded, value, position + 1)
                : AppendAsItIs(expanded, value, position);
        }

        return position + 1;
    }

    private static int AppendAsItIs(StringBuilder expanded, string value, int position)
    {
        expanded.Append(value[position]);
        return position + 1;
    }

    private static int AppendEscaped(StringBuilder expanded, string value, int position)
    {
        if (position == value.Length)
        {
            return position;
        }

        int letter = EscapeLetters.IndexOf(value[position]);
        expanded.Append(letter < 0 ? value[position] : EscapedCharacters[letter]);
        return position + 1;
    }

    // $name, $section::name, ${...} or $(...); null for one with no value or no closing bracket.
    private string? TakeVariable(string value, ref int position)
    {
        char closing = ClosingBracketAt(value, position);
        position += closing == None ? 0 : 1;
        string name = TakeVariableName(value, ref position);
        string section = _currentSection;
        if (value.AsSpan(position).StartsWith(SectionSeparator))
        {
            position += SectionSeparator.Length;
            section = name;
            name = TakeVariableName(value, ref position);
        }

        return closing == None || TakesCharacter(value, ref position, closing) ? Value(section, name) : null;
    }

    private static bool TakesCharacter(string value, ref int position, char expected) =>
        position < value.Length && value[position++] == expected;

    private static char ClosingBracketAt(string value, int position) =>
        position == value.Length ? None
            : value[position] switch
            {
                '{' => '}',
                '(' => ')',
                _ => None,
            };

    private static string TakeVariableName(string value, ref int position)
    {
        int start = position;
        while (position < value.Length && (char.IsAsciiLetterOrDigit(value[position]) || value[position] == '_'))
        {
            position++;
        }

        return value[start..position];
    }
}
