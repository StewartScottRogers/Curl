using System.Text;
using System.Text.RegularExpressions;

namespace Curl.Conformance;

/// <summary>
/// The strip line test3039, test3040 and test3041 run on each line of the progress meter the client wrote
/// to keep only its numbers: <c>$_ = /PATTERN/ ? "TEMPLATE" : "";</c>. A line the pattern matches becomes the
/// template, a Perl double-quoted string in which <c>$1</c>, <c>$2</c> and so on stand for the pattern's capture
/// groups and <c>\r</c>, <c>\n</c>, <c>\t</c> for control characters; any other line becomes empty. The pattern is
/// run as a .NET regular expression, with no <c>eval</c>.
/// </summary>
internal sealed class UpstreamPerlMatchExtraction : IUpstreamPerlLineEdit
{
    private static readonly Regex ProgramForm = new(
        @"^\$_ = /(?<pattern>(?:\\.|[^/\\])*)/ \? ""(?<template>(?:\\.|[^""\\])*)"" : """";?$",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        UpstreamRegex.MatchTimeout);

    private readonly Regex pattern;
    private readonly string template;

    private UpstreamPerlMatchExtraction(Regex pattern, string template)
    {
        this.pattern = pattern;
        this.template = template;
    }

    /// <summary>Reads one line of Perl as the match extraction.</summary>
    /// <param name="line">The line, without its line feed.</param>
    /// <returns>The edit, or <see langword="null"/> when the line has another form or its pattern does not compile.</returns>
    public static UpstreamPerlMatchExtraction? Parse(string line)
    {
        Match form = ProgramForm.Match(line.Trim());
        return form.Success && UpstreamRegex.TryCreate(form.Groups["pattern"].Value, RegexOptions.CultureInvariant) is { } regex
            ? new UpstreamPerlMatchExtraction(regex, form.Groups["template"].Value)
            : null;
    }

    /// <inheritdoc/>
    public string Apply(string line)
    {
        Match match = pattern.Match(line);
        return match.Success ? Expand(match) : string.Empty;
    }

    // A Perl double-quoted string: a backslash escapes the next character (\r, \n and \t are control characters),
    // and $ followed by digits is a capture group, empty when the group did not take part.
    private string Expand(Match match)
    {
        StringBuilder text = new();
        for (int index = 0; index < template.Length; index++)
        {
            if (template[index] == '\\')
            {
                // ProgramForm keeps every backslash with the character it escapes.
                index++;
                text.Append(Escaped(template[index]));
            }
            else if (template[index] == '$' && index + 1 < template.Length && char.IsAsciiDigit(template[index + 1]))
            {
                text.Append(match.Groups[template[index + 1] - '0'].Value);
                index++;
            }
            else
            {
                text.Append(template[index]);
            }
        }

        return text.ToString();
    }

    private static char Escaped(char character) =>
        character switch
        {
            'r' => '\r',
            'n' => '\n',
            't' => '\t',
            _ => character,
        };
}
