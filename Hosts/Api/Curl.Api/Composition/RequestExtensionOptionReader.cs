using Curl.Api.Codes;
using Curl.Api.Errors;
using Curl.Cli;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Arguments;
using Curl.Extension.Composition;

namespace Curl.Api;

/// <summary>
/// Reads <see cref="CurlRequest.ExtensionOptions"/> into the extension option values the engine hands the extensions'
/// hooks (ADR-1625), refusing them as the <c>curl</c> tool's parser refuses the same options on a command line: by the
/// same registry (<see cref="ExtensionCommandLineOptions.For"/>) and with the same <see cref="CommandLineRefusal"/> texts.
/// </summary>
internal sealed class RequestExtensionOptionReader
{
    /// <summary>The length of <c>curl: </c>, which the tool puts before a refusal's text and an exception's message leaves out.</summary>
    private const int ToolPrefixLength = 6;

    private readonly Dictionary<string, ExtensionOption> optionsByName;
    private readonly HashSet<string> commandLineOnlyNames;

    /// <summary>A reader that knows <paramref name="options"/>, refusing those named in <paramref name="commandLineOnlyNames"/>.</summary>
    /// <param name="options">The extension options a request may set.</param>
    /// <param name="commandLineOnlyNames">The names of the options an argument expander rewrites the command line for (ADR-1040), which a request cannot carry.</param>
    internal RequestExtensionOptionReader(IEnumerable<ExtensionOption> options, IEnumerable<string> commandLineOnlyNames)
    {
        optionsByName = options.ToDictionary(option => option.Name, StringComparer.Ordinal);
        this.commandLineOnlyNames = new HashSet<string>(commandLineOnlyNames, StringComparer.Ordinal);
    }

    /// <summary>Gets a reader that knows no option, so it refuses every name as unknown: a client whose engine runs no extension.</summary>
    internal static RequestExtensionOptionReader None { get; } = new([], []);

    /// <summary>
    /// The reader of the registered extension options, as the tool's parser is given them: none while
    /// <paramref name="readEnvironmentVariable"/> reads <c>CURL_EXTENSIONS</c> as <c>0</c>.
    /// </summary>
    /// <param name="readEnvironmentVariable">Reads <c>CURL_EXTENSIONS</c>.</param>
    /// <returns>The reader.</returns>
    internal static RequestExtensionOptionReader For(Func<string, string?> readEnvironmentVariable) =>
        new(ExtensionCommandLineOptions.For(readEnvironmentVariable, CommandLineParser.IsCurlLongOption), ExpanderOptionNames(ExtensionArgumentExpanderCatalogue.Entries));

    /// <summary>The names of the options <paramref name="expanders"/> consume: each one's own and, for a trailing expander, its companions.</summary>
    /// <param name="expanders">The argument expanders.</param>
    /// <returns>The names.</returns>
    internal static IEnumerable<string> ExpanderOptionNames(IEnumerable<IArgumentExpander> expanders) =>
        expanders.SelectMany(expander => expander is ITrailingArgumentExpander trailing ? trailing.CompanionOptions.Append(expander.Option) : [expander.Option]).Select(option => option.Name);

    /// <summary>The values of <paramref name="options"/> by long name: a flag's empty, an option's its value; the last of two wins.</summary>
    /// <param name="options">The request's option names and values.</param>
    /// <returns>The values.</returns>
    /// <exception cref="CurlException">An option is unknown, only the command line carries it, or it takes a value and has none; <see cref="CurlCode.FailedInit"/>.</exception>
    internal Dictionary<string, string> ValuesOf(IReadOnlyList<KeyValuePair<string, string?>> options)
    {
        Dictionary<string, string> values = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string?> option in options)
        {
            ExtensionOption known = KnownOption(option.Key);
            values[known.Name] = ValueOf(known, option.Value);
        }

        return values;
    }

    /// <summary>The registered option <paramref name="name"/> names, with or without its leading <c>--</c>.</summary>
    /// <param name="name">The name the request gave.</param>
    /// <returns>The option.</returns>
    /// <exception cref="CurlException">No such option, or one only the command line carries.</exception>
    private ExtensionOption KnownOption(string name)
    {
        string longName = name.StartsWith("--", StringComparison.Ordinal) ? name[2..] : name;
        if (commandLineOnlyNames.Contains(longName))
        {
            throw new CurlException(CurlCode.FailedInit, $"option --{longName}: rewrites the command line and cannot be set on a request");
        }

        return optionsByName.TryGetValue(longName, out ExtensionOption? option) ? option : throw Refused(CommandLineRefusal.UnknownOption("--" + longName));
    }

    /// <summary>A flag's value, the empty string, or a value option's given value.</summary>
    /// <param name="option">The option.</param>
    /// <param name="value">The value the request gave, or <see langword="null"/>.</param>
    /// <returns>The value.</returns>
    /// <exception cref="CurlException">The option takes a value and <paramref name="value"/> is <see langword="null"/>.</exception>
    private static string ValueOf(ExtensionOption option, string? value) =>
        option.Argument == ExtensionOptionArgument.None
            ? string.Empty
            : value ?? throw Refused(CommandLineRefusal.RequiresParameter("--" + option.Name));

    /// <summary>The exception for a refusal: its exit code and the <c>curl: option ...</c> line without the tool's <c>curl: </c>.</summary>
    /// <param name="refusal">The command line's refusal.</param>
    /// <returns>The exception.</returns>
    internal static CurlException Refused(CommandLineRefusal refusal) =>
        new((CurlCode)(int)refusal.ExitCode, refusal.StandardErrorLines[^2][ToolPrefixLength..]);
}
