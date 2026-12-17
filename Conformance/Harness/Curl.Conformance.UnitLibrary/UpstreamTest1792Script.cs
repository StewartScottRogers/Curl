using System.Globalization;

namespace Curl.Conformance;

/// <summary>
/// Emulates upstream's <c>tests/test1792.pl</c> (curl 8.24.0), which case 1792 runs as a postcheck to
/// verify the transfer stopped at the connect timeout and not at the total timeout, without running Perl.
/// </summary>
/// <remarks>
/// The script takes the file curl's <c>--write-out '%{time_total} %{time_appconnect}'</c> wrote and reads its first
/// line as two numbers. It exits 1 when the file cannot be opened, when there is no second number, or when
/// <c>time_total - time_appconnect</c> is <see cref="LimitSeconds"/> or more; otherwise 0. Perl reads the numbers as
/// their numeric prefix, so a word counts as 0.
/// </remarks>
internal static class UpstreamTest1792Script
{
    /// <summary>The file name of the upstream script this class emulates.</summary>
    public const string ScriptName = "test1792.pl";

    /// <summary>The elapsed seconds, after the control connection setup, at which the check fails.</summary>
    public const double LimitSeconds = 2.8;

    /// <summary>Runs a <c>%PERL</c> line when its program is <c>test1792.pl</c>.</summary>
    /// <param name="arguments">The expanded line after the Perl program's name, starting with the script's path.</param>
    /// <returns>What the script did, or <see langword="null"/> when the line runs another program.</returns>
    public static UpstreamPerlOneLinerResult? Run(string arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        IReadOnlyList<string> words = UpstreamCommandLineSplitter.Split(arguments).Arguments;
        if (words.Count == 0 || Path.GetFileName(words[0]) != ScriptName)
        {
            return null;
        }

        return new(words.Count > 1 && File.Exists(words[1]) && ElapsedIsUnderLimit(File.ReadLines(words[1]).FirstOrDefault("")) ? 0 : 1, "");
    }

    private static bool ElapsedIsUnderLimit(string line)
    {
        string[] numbers = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return numbers.Length >= 2 && NumericPrefix(numbers[0]) - NumericPrefix(numbers[1]) < LimitSeconds;
    }

    private static double NumericPrefix(string text)
    {
        int length = 0;
        while (length < text.Length && (char.IsAsciiDigit(text[length]) || text[length] == '.'))
        {
            length++;
        }

        return double.TryParse(text.AsSpan(0, length), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : 0;
    }
}
