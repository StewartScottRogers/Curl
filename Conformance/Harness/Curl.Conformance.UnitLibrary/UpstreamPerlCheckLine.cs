namespace Curl.Conformance;

/// <summary>
/// Runs a <c>%PERL</c> precheck or postcheck line without Perl (BL-1894): a <c>-e</c> one-liner
/// <see cref="UpstreamPerlOneLiner"/> interprets, or a line whose program is upstream's
/// <c>tests/libtest/test610.pl</c> (<see cref="UpstreamTest610Script"/>) or <c>test613.pl</c>
/// (<see cref="UpstreamTest613Script"/>), or <c>test1013.pl</c> (<see cref="UpstreamTest1013Script"/>) or
/// <c>test1022.pl</c> (<see cref="UpstreamTest1022Script"/>) or <c>test3500.pl</c> (<see cref="UpstreamTest3500Script"/>), whichever
/// folder <c>%SRCDIR</c> names.
/// </summary>
internal static class UpstreamPerlCheckLine
{
    // The emulated scripts by file name: one line each, so a new script adds one line here and no branch to RunLine.
    private static readonly Dictionary<string, Func<string, UpstreamPerlOneLinerResult?>> Scripts = new(StringComparer.Ordinal)
    {
        [UpstreamTest610Script.ScriptName] = UpstreamTest610Script.Run,
        [UpstreamTest613Script.ScriptName] = UpstreamTest613Script.Run,
        [UpstreamTest1013Script.ScriptName] = UpstreamTest1013Script.Run,
        [UpstreamTest1022Script.ScriptName] = UpstreamTest1022Script.Run,
        [UpstreamTest1792Script.ScriptName] = UpstreamTest1792Script.Run,
        [UpstreamTest3500Script.ScriptName] = UpstreamTest3500Script.Run,
    };

    /// <summary>Whether a check line is <c>%PERL</c> running a one-liner or script the harness emulates.</summary>
    /// <param name="line">An expanded precheck or postcheck line.</param>
    /// <returns><see langword="true"/> when <see cref="RunLine"/> would run it.</returns>
    public static bool Interprets(string line) =>
        UpstreamPerlOneLiner.Interprets(line) || ScriptArguments(line) is not null;

    /// <summary>Runs a check line when it is <c>%PERL</c> running a one-liner or script the harness emulates.</summary>
    /// <param name="line">An expanded precheck or postcheck line.</param>
    /// <param name="operatingSystemName">Perl's <c>$^O</c> for the platform the case stands for.</param>
    /// <returns>What the line did, or <see langword="null"/> when the harness does not emulate it.</returns>
    public static UpstreamPerlOneLinerResult? RunLine(string line, string operatingSystemName) =>
        UpstreamPerlOneLiner.RunLine(line, operatingSystemName)
            ?? (ScriptArguments(line) is { } arguments ? Scripts[Path.GetFileName(arguments.Split(' ', 2)[0])](arguments) : null);

    private static string? ScriptArguments(string line)
    {
        string trimmed = line.Trim();
        if (!trimmed.StartsWith(UpstreamPerlOneLiner.Program + " ", StringComparison.Ordinal))
        {
            return null;
        }

        string arguments = trimmed[(UpstreamPerlOneLiner.Program.Length + 1)..].TrimStart();
        string program = arguments.Split(' ', 2)[0];
        return Scripts.ContainsKey(Path.GetFileName(program)) ? arguments : null;
    }
}
