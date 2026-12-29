using System.Text;
using Curl.Cli;
using Curl.Engine;
using Curl.Extension.Composition;

namespace Curl.Console;

// --help, --version, --manual and --ai-help.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// The lines an option asking for information instead of a transfer prints on standard output:
    /// <see cref="CurlVersionText" />'s for the running system for <c>-V</c> / <c>--version</c>,
    /// <see cref="CurlManual" />'s for <c>-M</c> / <c>--manual</c>, and <see cref="CurlHelpText" />'s at
    /// <c>terminalColumns</c> for <c>-h</c> / <c>--help</c> with no subject, a category, <c>all</c> or
    /// <c>category</c>, and <see cref="TlsBuildInformation" />'s for <c>--engine list</c> and
    /// <c>--dump-ca-embed</c>. Parsing ends at the first of these options, so at most one is set.
    /// </summary>
    /// <param name="options">The parsed options.</param>
    /// <returns>
    /// The lines, without terminators; <see langword="null" /> when no such option was given, or
    /// <c>--help</c> names an option, whose manual section <see cref="WriteOptionManualSectionAsync" /> writes.
    /// </returns>
    private IReadOnlyList<string>? InformationLines(CommandLineOptions options) => options switch
    {
        { VersionRequested: true } => CurlVersionText.Lines(runsOnWindows, OperatingSystem.IsMacOS()),
        { ManualRequested: true } => CurlManual.Lines(),
        { HelpRequested: true, HelpSubject: var subject } when !CurlHelpText.IsOptionSubject(subject) =>
            CurlHelpText.Lines(subject, terminalColumns, ExtensionsAreOn),
        _ => ExtensionsOrBuildInformationLines(options),
    };

    /// <summary>The section <c>--ai-help extensions</c> ends with: Curl's own diagnostic-log options, which belong to no extension and are unknown under <c>CURL_EXTENSIONS=0</c> (BL-4937).</summary>
    private const string CurlOnlyOptionsMarkdown = "## diagnostic-log\n\nCurl's own diagnostic log, not curl's -v.\n\n- Schemes: none\n- Options: `--log-level <level>` (none, error, warning, info or verbose), `--log-file <file>` (where the log is written)\n\n";

    /// <summary>The <c>--extended-help</c> line for the options of <see cref="CurlOnlyOptionsMarkdown" />.</summary>
    private static readonly string[] CurlOnlyOptionLines =
    [
        "diagnostic-log: Curl's own diagnostic log, not curl's -v: --log-level <level> sets how much is logged and --log-file <file> where. Schemes: none. Options: --log-level <level>, --log-file <file>.",
    ];

    // curl ignores a failed write of its help, version, manual and --libcurl text: exit 0 to a full or closed standard output (STD-642).
    private WriteFailureIgnoringStream InformationStandardOutput => new(standardOutput);

    /// <summary>Whether <c>CURL_EXTENSIONS</c> is anything but <c>0</c>: under <c>0</c> the help pages are curl's own.</summary>
    private bool ExtensionsAreOn => EnvironmentVariables(ExtensionSwitch.Variable) != "0";

    /// <summary>
    /// The lines <see cref="InformationLines" /> gives for the rest: <see cref="ExtensionListing" />'s for
    /// <c>--extended-help</c>, Curl's own option (ADR-1008), otherwise <see cref="TlsBuildInformation" />'s.
    /// </summary>
    /// <param name="options">The parsed options.</param>
    /// <returns>The lines, or <see langword="null" /> when no such option was given.</returns>
    private IReadOnlyList<string>? ExtensionsOrBuildInformationLines(CommandLineOptions options) =>
        options.ExtendedHelpRequested
            ? [.. ExtensionListing.Lines(EnvironmentVariables), .. CurlOnlyOptionLines]
            : TlsBuildInformation.Lines(EasyOptionsFromCommandLine.TlsOf(options), options.CaEmbedDumpRequested);

    /// <summary>
    /// Writes the page each <c>help</c> / <c>-h</c> line of a <c>-K</c> or default config file asked for,
    /// in the order read and before anything else, as curl 8.21.0 prints each as it reads the line and
    /// carries on: the usage page, a category or <c>all</c> on standard output, an option's manual section
    /// through <see cref="WriteOptionManualSectionAsync" /> (CGR-049, BL-3578).
    /// </summary>
    /// <param name="subjects">The subjects; a <see langword="null" /> entry asks for the usage page.</param>
    /// <returns>A task that completes when every page is flushed.</returns>
    private async Task WriteConfigFileHelpPagesAsync(IReadOnlyList<string?> subjects)
    {
        foreach (string? subject in subjects)
        {
            if (CurlHelpText.IsOptionSubject(subject))
            {
                await WriteOptionManualSectionAsync(subject!).ConfigureAwait(false);
                continue;
            }

            await WriteStandardOutputLinesAsync(CurlHelpText.Lines(subject, terminalColumns, ExtensionsAreOn)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Writes what <c>--help &lt;option&gt;</c> prints, as curl 8.21.0 does: the option's
    /// <see cref="CurlOptionManualSection" /> on standard output, or, for a subject naming no option,
    /// <see cref="CurlOptionManualSection.IncorrectOptionNameMessage" /> on standard error.
    /// </summary>
    /// <param name="subject">The subject, starting with <c>-</c>.</param>
    /// <returns>A task that completes when the output is flushed.</returns>
    private async Task WriteOptionManualSectionAsync(string subject)
    {
        if (CurlOptionManualSection.TryGetLines(subject, out IReadOnlyList<string> lines, ExtensionsAreOn))
        {
            await WriteStandardOutputLinesAsync(lines).ConfigureAwait(false);
        }
        else
        {
            await WriteErrorLineAsync(CurlOptionManualSection.IncorrectOptionNameMessage).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Writes what <c>--ai-help [subject]</c> prints: <see cref="CurlAiHelpText" />'s Markdown as it is, its
    /// lines ending in <c>\n</c> on every platform, or, for a subject naming no category,
    /// <see cref="CurlAiHelpText.UnknownCategoryLines" /> as <c>--help</c> writes them.
    /// </summary>
    /// <param name="subject">The subject, <see langword="null" /> for the index.</param>
    /// <returns>A task that completes when the output is flushed.</returns>
    private async Task WriteAiHelpAsync(string? subject)
    {
        if (CurlAiHelpText.IsExtensionsSubject(subject))
        {
            await InformationStandardOutput.WriteAsync(Encoding.UTF8.GetBytes(ExtensionListing.Markdown(EnvironmentVariables) + CurlOnlyOptionsMarkdown)).ConfigureAwait(false);
            await InformationStandardOutput.FlushAsync().ConfigureAwait(false);
        }
        else if (CurlAiHelpText.TryGetMarkdown(subject, out string markdown))
        {
            await InformationStandardOutput.WriteAsync(Encoding.UTF8.GetBytes(markdown)).ConfigureAwait(false);
            await InformationStandardOutput.FlushAsync().ConfigureAwait(false);
        }
        else
        {
            await WriteStandardOutputLinesAsync(CurlAiHelpText.UnknownCategoryLines()).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Writes <paramref name="lines" /> to standard output as UTF-8, each followed by
    /// <see cref="Environment.NewLine" />, in one write.
    /// </summary>
    /// <param name="lines">The lines, without terminators.</param>
    /// <returns>A task that completes when the lines are flushed.</returns>
    private async Task WriteStandardOutputLinesAsync(IReadOnlyList<string> lines)
    {
        StringBuilder text = new();
        foreach (string line in lines)
        {
            text.Append(line).Append(Environment.NewLine);
        }

        byte[] bytes = Encoding.UTF8.GetBytes(text.ToString());
        await InformationStandardOutput.WriteAsync(bytes).ConfigureAwait(false);
        await InformationStandardOutput.FlushAsync().ConfigureAwait(false);
    }
}
