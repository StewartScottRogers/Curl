using Curl.Cli;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Arguments;
using Curl.Extension.Composition;

namespace Curl.Console;

// Parsing the command line, extension options and expanders included.
internal sealed partial class CurlCommandRunner
{
    /// <summary>The <see cref="DefaultConfigFileSearch" /> used when the runner is given none: it lists no path.</summary>
    private static readonly DefaultConfigFileSearch NoDefaultConfigFile = new(_ => null, false, null, null);

    /// <summary>
    /// Parses <paramref name="arguments" /> after the default config file, reading the config files
    /// with the runner's reader, checking paths on disk and asking the console for a missing
    /// <c>-u</c> password.
    /// </summary>
    /// <param name="arguments">The command-line arguments, without the program name.</param>
    /// <param name="fileReader">Reads the config files and <c>@file</c> values, recording each path.</param>
    /// <returns>The parse result.</returns>
    private CommandLineParseResult ParseCommandLine(IReadOnlyList<string> arguments, RecordingDataFileReader fileReader) =>
        CommandLineParser.Parse(
            arguments,
            CommandLineParser.PathExistsOnDisk,
            ConsolePasswordPrompt.ForProcessConsole,
            fileReader,
            defaultConfigFileSearch ?? NoDefaultConfigFile,
            parsesAsWindowsBuild ?? OperatingSystem.IsWindows(),
            EnvironmentVariables,
            parsesAsQuicBuild,
            parsesAsEchBuild,
            actsAsCAresBuild: false,
            ParsedExtensionOptions,
            ExtensionsAreOn,
            ExtensionListing.Schemes(EnvironmentVariables),
            actsAsNtlmBuild: ParsesAsNtlmBuild);

    /// <summary>
    /// Whether the run reads the command line, and sets <c>CURLOPT_HTTPAUTH</c> and <c>CURLOPT_PROXYAUTH</c>, as a curl built with
    /// NTLM does (ADR-1644): the runner's own choice when it was given one, otherwise whether extensions are on, because
    /// <c>--ntlm</c> and <c>--proxy-ntlm</c> are the NTLM extension's under <c>CURL_EXTENSIONS</c>.
    /// </summary>
    private bool ParsesAsNtlmBuild => parsesAsNtlmBuild ?? ExtensionSwitch.AreOn(EnvironmentVariables);

    /// <summary>
    /// Gives <paramref name="arguments" /> with each extension expander's option and value replaced by the
    /// expander's arguments (ADR-1040): unchanged under <c>CURL_EXTENSIONS=0</c>, so the parser then refuses the
    /// option as curl refuses an unknown one. The expanders read files through the runner's reader.
    /// </summary>
    /// <param name="arguments">The command-line arguments, without the program name.</param>
    /// <returns>The arguments the parser reads.</returns>
    /// <exception cref="ArgumentExpansionException">An expander could not expand its option's value.</exception>
    private IReadOnlyList<string> ExpandedArguments(IReadOnlyList<string> arguments) =>
        EnvironmentVariables(ExtensionSwitch.Variable) == "0"
            ? arguments
            : ArgumentExpansion.Expand(arguments, argumentExpanders ?? ExtensionArgumentExpanderCatalogue.Entries, new ArgumentExpansionContext(EnvironmentVariables, ReadExpansionFile));

    /// <summary>Reads a file an argument expander names through the runner's reader.</summary>
    /// <param name="path">The file's path.</param>
    /// <returns>Every byte of the file, or <see langword="null" /> when it cannot be read.</returns>
    private byte[]? ReadExpansionFile(string path) =>
        DataFileReader.TryReadFile(path, out byte[] contents) ? contents : null;

    /// <summary>
    /// Gets the extension options the parser reads where curl has no option of that name (ADR-1006): none under
    /// <c>CURL_EXTENSIONS=0</c>, so the parser refuses each as curl refuses an unknown option; otherwise the options
    /// the runner was given, else every registered extension's.
    /// </summary>
    private IReadOnlyList<CommandLineExtensionOption> ParsedExtensionOptions =>
        EnvironmentVariables(ExtensionSwitch.Variable) == "0"
            ? []
            : ToParserOptions(extensionOptions ?? ExtensionCommandLineOptions.For(EnvironmentVariables, IsCurlLongOption), ExpanderOptionNames);

    /// <summary>Gives the parser's form of each extension option, those an expander consumes marked command-line only.</summary>
    private static IReadOnlyList<CommandLineExtensionOption> ToParserOptions(IEnumerable<ExtensionOption> options, HashSet<string> commandLineOnlyNames)
    {
        List<CommandLineExtensionOption> parserOptions = [];
        foreach (ExtensionOption option in options)
        {
            parserOptions.Add(ToParserOption(option, commandLineOnlyNames));
        }

        return parserOptions;
    }

    /// <summary>Gives the names of the options the argument expanders consume (their own and their companions), which a config file cannot carry (ADR-1040).</summary>
    private HashSet<string> ExpanderOptionNames =>
        [.. (argumentExpanders ?? ExtensionArgumentExpanderCatalogue.Entries).SelectMany(expander => expander is ITrailingArgumentExpander trailing ? trailing.CompanionOptions.Append(expander.Option) : [expander.Option]).Select(option => option.Name)];

    /// <summary>
    /// Reports whether a long name is one of curl's own options, created once with <see langword="new" /> so no
    /// use of it carries the compiler's method-group cache.
    /// </summary>
    private static readonly Func<string, bool> IsCurlLongOption = new(CommandLineParser.IsCurlLongOption);

    /// <summary>Gives the parser's form of an extension's option: its long name, and whether it takes a value.</summary>
    /// <param name="option">The extension's option.</param>
    /// <param name="commandLineOnlyNames">The names of the options only the command line carries.</param>
    /// <returns>The option, taking a value when its argument is <see cref="ExtensionOptionArgument.Value" />.</returns>
    private static CommandLineExtensionOption ToParserOption(ExtensionOption option, HashSet<string> commandLineOnlyNames) =>
        new(option.Name, option.Argument == ExtensionOptionArgument.Value, commandLineOnlyNames.Contains(option.Name));
}
