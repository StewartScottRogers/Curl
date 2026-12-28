using System.Diagnostics.CodeAnalysis;
using Curl.Protocol.Abstractions;

namespace Curl.Cli;

/// <summary>
/// Reads a command line into <see cref="CommandLineOptions"/> the way curl 8.21.0 does,
/// driven by <see cref="CommandLineOptionTable"/>. Short options bundle (<c>-sS</c>) and a
/// value letter takes the rest of its bundle (<c>-ofile</c>) or else the next argument;
/// long options match exactly and accept <c>--name=value</c>; <c>--no-&lt;name&gt;</c> turns off
/// a row built with <see cref="CommandLineOption.NegatableFlag"/> or <see cref="CommandLineOption.NegatableFlagThatCanRefuse"/> and is refused for any other
/// row (see <see cref="CommandLineOptionTable"/>); the first <c>--</c> ends
/// option parsing; every other argument is a URL. An empty URL argument is refused as
/// blank; an option's value, empty or not, is handed unchanged to the row's
/// <see cref="CommandLineOption.Apply"/>, which decides whether to refuse it. Parsing stops
/// at the first refusal. Warning lines a row adds while applying its value (a file name that
/// looks like a flag) are carried on the result, accepted or refused. A command line that is
/// read without refusal but names no URL is
/// refused with <see cref="CommandLineRefusal.NoUrlSpecified"/>; an empty command line is
/// refused with <see cref="CommandLineRefusal.EmptyCommandLine"/>, the try-help line alone. Its file-system questions (whether the path given to <c>--netrc-file</c>, <c>--cacert</c>, <c>--crlfile</c>,
/// <c>--proxy-cacert</c>, <c>--proxy-crlfile</c> or <c>--knownhosts</c> exists, and whether the default config file exists) are asked through a check <see cref="Parse(IReadOnlyList{string}, Func{string, bool}, IPasswordPrompt, IDataFileReader)"/>
/// takes as a parameter. When the whole command line is read without refusal and the last
/// <c>-u</c> / <c>--user</c> or <c>-U</c> / <c>--proxy-user</c> names a user with no colon, it asks the
/// injected <see cref="IPasswordPrompt"/> for the password, host first, before the no-URL check, as curl 8.21.0 does
/// (<c>curl -u bob</c> prompts, then reports no URL; <c>curl -u bob --bogus</c> never prompts).
/// A <c>-d</c> / <c>--data</c> value starting with <c>@</c> is read, while parsing, through the
/// injected <see cref="IDataFileReader"/>: the file it names, or standard input for <c>@-</c>.
/// A <c>-F</c> / <c>--form</c> value is read into form parts by <see cref="MultipartFormField"/>,
/// and a command line that asks for a form and a <c>-d</c> body both is refused once read, with
/// <see cref="CommandLineRefusal.FormAndDataBoth"/>, as is a <c>-C</c> byte offset beside either, with
/// <see cref="CommandLineRefusal.ContinueAtWithBody"/>.
/// A <c>-K</c> / <c>--config</c> file is read through the same reader and its lines applied in
/// place of the option (see <see cref="ConfigFileApplier"/>). Only the overload taking a
/// <see cref="DefaultConfigFileSearch"/> reads the default config file (<c>.curlrc</c>) first; the others
/// never do. What they return still depends on the machine's environment: a
/// <c>--variable %name</c> reads this process's environment (ADR-0064), off Windows every parse reads <c>CURL_CA_BUNDLE</c>,
/// <c>SSL_CERT_DIR</c> and <c>SSL_CERT_FILE</c> (see <see cref="CaCertificateEnvironment"/>), and refusal texts read <c>COLUMNS</c>. An option given as
/// <c>--expand-&lt;name&gt;</c> has its value expanded by <see cref="VariableExpansion"/> first.
/// <c>-V</c> / <c>--version</c> on the command line ends parsing where it stands, even inside a bundle,
/// with <see cref="CommandLineParseResult.InformationRequested(CommandLineOptions)"/>: the arguments after it
/// are neither read nor refused, no password is asked for and no URL is needed, as in curl 8.21.0
/// (<c>curl -V --bogus</c> prints the version; <c>curl --bogus -V</c> is refused). <c>-M</c> / <c>--manual</c>
/// and <c>-h</c> / <c>--help</c> end it the same way, <c>--help</c> first reading its subject (see
/// <see cref="CommandLineOption.Subject"/>), with <see cref="CommandLineParseResult.InformationRequested(CommandLineOptions)"/>.
/// <c>-:</c> / <c>--next</c>, on the command line or as a <c>next</c> line of a config file, ends one
/// option group and starts the next (see <see cref="CommandLineOptions.StartNextGroup"/>): every
/// argument and config file line is read into the group being filled in, the options
/// <see cref="CommandLineOptionTable.GlobalOptionLongNames"/> lists are shared by every group, and
/// <see cref="CommandLineParseResult.Groups"/> returns the groups in order.
/// </summary>
/// <remarks>
/// It neither validates URLs nor opens files itself. Checked against the local curl 8.21.0 on
/// 2026-09-26; options per <see href="https://curl.se/docs/manpage.html"/>.
/// </remarks>
public static class CommandLineParser
{
    private const string EndOfOptions = "--";

    private const string NegationPrefix = "no-";

    private const string ExpansionPrefix = "expand-";

    /// <summary>Reads this process's environment, for the overloads given no reader of their own.</summary>
    private static readonly Func<string, string?> ProcessEnvironmentVariable = EnvironmentVariableBytes.Read;

    /// <summary>Parses <paramref name="arguments"/>, the command line without the program name.</summary>
    /// <param name="arguments">The arguments; a <see langword="null"/> element reads as an empty argument.</param>
    /// <returns>
    /// The parsed options, or the first refusal met; every refusal carries
    /// <see cref="Curl.Protocol.Abstractions.CurlExitCode.FailedInit"/>, except a <c>-d @file</c>, a
    /// <c>--url @file</c> or a <c>-K</c> file that cannot be read, which carry
    /// <see cref="Curl.Protocol.Abstractions.CurlExitCode.ReadError"/>, and a <c>--proto-default</c> naming an
    /// unknown scheme, which carries <see cref="Curl.Protocol.Abstractions.CurlExitCode.UnsupportedProtocol"/>.
    /// Never throws for a non-null list, unless reading standard input for <c>-d @-</c> fails.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="arguments"/> is <see langword="null"/>.</exception>
    public static CommandLineParseResult Parse(IReadOnlyList<string> arguments) =>
        Parse(arguments, PathExistsOnDisk, ConsolePasswordPrompt.ForProcessConsole, DiskDataFileReader.ForProcess);

    /// <summary>
    /// Parses <paramref name="arguments"/>, asking <paramref name="pathExists"/> whether a path an
    /// option names exists, where curl checks while parsing (<c>--cacert</c>).
    /// </summary>
    /// <param name="arguments">The arguments; a <see langword="null"/> element reads as an empty argument.</param>
    /// <param name="pathExists">Reports whether a file or directory exists at a path.</param>
    /// <returns>
    /// The parsed options, or the first refusal met; every refusal carries
    /// <see cref="Curl.Protocol.Abstractions.CurlExitCode.FailedInit"/>, except a <c>-d @file</c>, a
    /// <c>--url @file</c> or a <c>-K</c> file that cannot be read, which carry
    /// <see cref="Curl.Protocol.Abstractions.CurlExitCode.ReadError"/>, and a <c>--proto-default</c> naming an
    /// unknown scheme, which carries <see cref="Curl.Protocol.Abstractions.CurlExitCode.UnsupportedProtocol"/>.
    /// Never throws for non-null arguments, unless reading standard input for <c>-d @-</c> fails.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="arguments"/> or <paramref name="pathExists"/> is <see langword="null"/>.</exception>
    public static CommandLineParseResult Parse(IReadOnlyList<string> arguments, Func<string, bool> pathExists) =>
        Parse(arguments, pathExists, ConsolePasswordPrompt.ForProcessConsole, DiskDataFileReader.ForProcess);

    /// <summary>
    /// Parses <paramref name="arguments"/>, asking <paramref name="pathExists"/> whether a path an
    /// option names exists (<c>--cacert</c>), <paramref name="passwordPrompt"/> for the password
    /// when <c>-u</c> / <c>--user</c> names a user with no colon, and <paramref name="dataFileReader"/>
    /// for the bytes of a <c>-d @file</c> or <c>-d @-</c>.
    /// </summary>
    /// <param name="arguments">The arguments; a <see langword="null"/> element reads as an empty argument.</param>
    /// <param name="pathExists">Reports whether a file or directory exists at a path.</param>
    /// <param name="passwordPrompt">Asks for the password of a <c>-u</c> user given without one; called at most once.</param>
    /// <param name="dataFileReader">Reads the file, or standard input, a <c>-d</c> / <c>--data</c> value starting with <c>@</c> or a <c>-K</c> / <c>--config</c> value names.</param>
    /// <returns>
    /// The parsed options, or the first refusal met; every refusal carries
    /// <see cref="Curl.Protocol.Abstractions.CurlExitCode.FailedInit"/>, except a <c>-d @file</c>, a
    /// <c>--url @file</c> or a <c>-K</c> file that cannot be read, which carry
    /// <see cref="Curl.Protocol.Abstractions.CurlExitCode.ReadError"/>, and a <c>--proto-default</c> naming an
    /// unknown scheme, which carries <see cref="Curl.Protocol.Abstractions.CurlExitCode.UnsupportedProtocol"/>.
    /// Never throws for non-null arguments, unless reading standard input for <c>-d @-</c> fails.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static CommandLineParseResult Parse(IReadOnlyList<string> arguments, Func<string, bool> pathExists, IPasswordPrompt passwordPrompt, IDataFileReader dataFileReader) =>
        Parse(arguments, pathExists, passwordPrompt, dataFileReader, OperatingSystem.IsWindows());

    /// <summary>
    /// Parses <paramref name="arguments"/> as the four-argument overload does, but as curl's build for
    /// the platform <paramref name="isWindows"/> names reads them rather than as this process's
    /// platform: on Windows the options its libcurl was built without are refused (<see cref="CommandLineOptions.ActsAsWindowsSchannelBuild"/>).
    /// </summary>
    /// <param name="arguments">The arguments; a <see langword="null"/> element reads as an empty argument.</param>
    /// <param name="pathExists">Reports whether a file or directory exists at a path.</param>
    /// <param name="passwordPrompt">Asks for the password of a <c>-u</c> user given without one; called at most once.</param>
    /// <param name="dataFileReader">Reads the file, or standard input, a <c>-d</c> / <c>--data</c> value starting with <c>@</c> or a <c>-K</c> / <c>--config</c> value names.</param>
    /// <param name="isWindows">Whether to read the arguments as curl's Windows Schannel build does.</param>
    /// <returns>As the four-argument overload returns.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static CommandLineParseResult Parse(IReadOnlyList<string> arguments, Func<string, bool> pathExists, IPasswordPrompt passwordPrompt, IDataFileReader dataFileReader, bool isWindows) =>
        Parse(arguments, pathExists, passwordPrompt, dataFileReader, [], isWindows);

    /// <summary>
    /// Parses <paramref name="arguments"/> as the four-argument overload does, after first reading
    /// curl's default config file (<c>.curlrc</c>) where <paramref name="defaultConfigFileSearch"/> finds
    /// it, as curl 8.21.0 does, unless the first argument starts with <c>-q</c> or is exactly
    /// <c>--disable</c>. See <see cref="ConfigFileApplier.ApplyDefaultFile"/> for how it is read.
    /// </summary>
    /// <param name="arguments">The arguments; a <see langword="null"/> element reads as an empty argument.</param>
    /// <param name="pathExists">Reports whether a file or directory exists at a path.</param>
    /// <param name="passwordPrompt">Asks for the password of a <c>-u</c> user given without one; called at most once.</param>
    /// <param name="dataFileReader">Reads the default config file, and every file an option names.</param>
    /// <param name="defaultConfigFileSearch">Lists where to look for the default config file; <see cref="DefaultConfigFileSearch.ForProcess"/> for this process.</param>
    /// <returns>
    /// As the four-argument overload returns, with the default config file's options applied before the
    /// command line's and <see cref="CommandLineOptions.DefaultConfigFile"/> naming it. An empty command
    /// line is accepted when the file names a URL.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static CommandLineParseResult Parse(IReadOnlyList<string> arguments, Func<string, bool> pathExists, IPasswordPrompt passwordPrompt, IDataFileReader dataFileReader, DefaultConfigFileSearch defaultConfigFileSearch) =>
        Parse(arguments, pathExists, passwordPrompt, dataFileReader, defaultConfigFileSearch, OperatingSystem.IsWindows());

    /// <summary>
    /// Parses <paramref name="arguments"/> after curl's default config file, as the overload without
    /// <paramref name="isWindows"/> does, but as curl's build for the platform <paramref name="isWindows"/>
    /// names reads them, as the five-argument overload taking <paramref name="isWindows"/> does.
    /// </summary>
    /// <param name="arguments">The arguments; a <see langword="null"/> element reads as an empty argument.</param>
    /// <param name="pathExists">Reports whether a file or directory exists at a path.</param>
    /// <param name="passwordPrompt">Asks for the password of a <c>-u</c> user given without one; called at most once.</param>
    /// <param name="dataFileReader">Reads the default config file, and every file an option names.</param>
    /// <param name="defaultConfigFileSearch">Lists where to look for the default config file; <see cref="DefaultConfigFileSearch.ForProcess"/> for this process.</param>
    /// <param name="isWindows">Whether to read the arguments as curl's Windows Schannel build does.</param>
    /// <returns>As the overload without <paramref name="isWindows"/> returns.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static CommandLineParseResult Parse(IReadOnlyList<string> arguments, Func<string, bool> pathExists, IPasswordPrompt passwordPrompt, IDataFileReader dataFileReader, DefaultConfigFileSearch defaultConfigFileSearch, bool isWindows) =>
        Parse(arguments, pathExists, passwordPrompt, dataFileReader, defaultConfigFileSearch, isWindows, ProcessEnvironmentVariable);

    /// <summary>
    /// Parses <paramref name="arguments"/> as the overload without <paramref name="readEnvironmentVariable"/>
    /// does, but imports a <c>--variable %name</c> through <paramref name="readEnvironmentVariable"/> rather
    /// than from this process's environment, so a run given its own environment sees it there too (BL-1943).
    /// </summary>
    /// <param name="arguments">The arguments; a <see langword="null"/> element reads as an empty argument.</param>
    /// <param name="pathExists">Reports whether a file or directory exists at a path.</param>
    /// <param name="passwordPrompt">Asks for the password of a <c>-u</c> user given without one; called at most once.</param>
    /// <param name="dataFileReader">Reads the default config file, and every file an option names.</param>
    /// <param name="defaultConfigFileSearch">Lists where to look for the default config file; <see cref="DefaultConfigFileSearch.ForProcess"/> for this process.</param>
    /// <param name="isWindows">Whether to read the arguments as curl's Windows Schannel build does.</param>
    /// <param name="readEnvironmentVariable">Reads an environment variable; <see langword="null"/> when it is not set.</param>
    /// <returns>As the overload without <paramref name="readEnvironmentVariable"/> returns.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static CommandLineParseResult Parse(IReadOnlyList<string> arguments, Func<string, bool> pathExists, IPasswordPrompt passwordPrompt, IDataFileReader dataFileReader, DefaultConfigFileSearch defaultConfigFileSearch, bool isWindows, Func<string, string?> readEnvironmentVariable) =>
        Parse(arguments, pathExists, passwordPrompt, dataFileReader, defaultConfigFileSearch, isWindows, readEnvironmentVariable, actsAsQuicBuild: false);

    /// <summary>
    /// Parses <paramref name="arguments"/> as the overload without <paramref name="actsAsQuicBuild"/> does, but,
    /// when <paramref name="actsAsQuicBuild"/> is <see langword="true"/>, as a curl built with a QUIC library
    /// reads them (<see cref="CommandLineOptions.ActsAsQuicBuild"/>): <c>--http3</c> and <c>--http3-only</c> are
    /// accepted rather than refused as every reference build refuses them (ADR-0540). The executable never asks
    /// for it; tests and the conformance harness do, to reach Curl's hand-built HTTP/3.
    /// </summary>
    /// <param name="arguments">The arguments; a <see langword="null"/> element reads as an empty argument.</param>
    /// <param name="pathExists">Reports whether a file or directory exists at a path.</param>
    /// <param name="passwordPrompt">Asks for the password of a <c>-u</c> user given without one; called at most once.</param>
    /// <param name="dataFileReader">Reads the default config file, and every file an option names.</param>
    /// <param name="defaultConfigFileSearch">Lists where to look for the default config file; <see cref="DefaultConfigFileSearch.ForProcess"/> for this process.</param>
    /// <param name="isWindows">Whether to read the arguments as curl's Windows Schannel build does.</param>
    /// <param name="readEnvironmentVariable">Reads an environment variable; <see langword="null"/> when it is not set.</param>
    /// <param name="actsAsQuicBuild">Whether to read the arguments as a curl built with a QUIC library does.</param>
    /// <param name="actsAsEchBuild">Whether to read the arguments as a curl built with ECH does, accepting <c>--ech</c> rather than refusing it as every reference build does (ADR-0918).</param>
    /// <param name="actsAsCAresBuild">Whether to read the arguments as a curl built with c-ares does, accepting <c>--dns-servers</c>, <c>--dns-interface</c>, <c>--dns-ipv4-addr</c> and <c>--dns-ipv6-addr</c> rather than refusing them as every reference build does (ADR-0841).</param>
    /// <param name="actsAsNtlmBuild">Whether to read the arguments as a curl built with NTLM does, accepting <c>--ntlm</c>, <c>--proxy-ntlm</c> and <c>--no-proxy-ntlm</c> rather than refusing them as curl 8.24.0, which dropped NTLM, does (ADR-1641).</param>
    /// <returns>As the overload without <paramref name="actsAsQuicBuild"/> returns.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static CommandLineParseResult Parse(IReadOnlyList<string> arguments, Func<string, bool> pathExists, IPasswordPrompt passwordPrompt, IDataFileReader dataFileReader, DefaultConfigFileSearch defaultConfigFileSearch, bool isWindows, Func<string, string?> readEnvironmentVariable, bool actsAsQuicBuild, bool actsAsEchBuild = false, bool actsAsCAresBuild = false, bool actsAsNtlmBuild = false)
    {
        ArgumentNullException.ThrowIfNull(defaultConfigFileSearch);

        return Parse(arguments, pathExists, passwordPrompt, dataFileReader, defaultConfigFileSearch.CandidatePaths(), isWindows, readEnvironmentVariable, actsAsQuicBuild, actsAsEchBuild, actsAsCAresBuild, actsAsNtlmBuild, [], knowsPortOnlyOptions: true, extensionSchemes: []);
    }

    /// <summary>
    /// Parses <paramref name="arguments"/> as the overload without <paramref name="extensionOptions"/> does, also
    /// reading each of <paramref name="extensionOptions"/> where curl has no option of its name (ADR-1006). A host
    /// whose extensions are off passes none, and <see langword="false"/> as <paramref name="knowsPortOnlyOptions"/>,
    /// so every such name, and every option only Curl has, is refused as curl refuses an unknown option (ADR-1402).
    /// </summary>
    /// <param name="arguments">The arguments; a <see langword="null"/> element reads as an empty argument.</param>
    /// <param name="pathExists">Reports whether a path exists, as for the overload with <paramref name="pathExists"/>.</param>
    /// <param name="passwordPrompt">Asks for a password, as for the overload with <paramref name="passwordPrompt"/>.</param>
    /// <param name="dataFileReader">Reads <c>-d @file</c>, as for the overload with <paramref name="dataFileReader"/>.</param>
    /// <param name="defaultConfigFileSearch">Where the default config file is looked for.</param>
    /// <param name="isWindows">Whether to read the arguments as curl on Windows does.</param>
    /// <param name="readEnvironmentVariable">Reads the run's environment.</param>
    /// <param name="actsAsQuicBuild">Whether to read the arguments as a curl built with QUIC does.</param>
    /// <param name="actsAsEchBuild">Whether to read the arguments as a curl built with ECH does.</param>
    /// <param name="actsAsCAresBuild">Whether to read the arguments as a curl built with c-ares does.</param>
    /// <param name="extensionOptions">The extensions' long options; no two share a name.</param>
    /// <param name="knowsPortOnlyOptions"><see langword="false"/> when the host's extensions are off: the options only Curl has, such as <c>--ai-help</c>, are then no options (BL-4937).</param>
    /// <param name="extensionSchemes">The URL schemes the extensions serve, which <c>--proto</c> and <c>--proto-redir</c> may then name beside curl's own (BL-6411); <see langword="null"/> or empty when extensions are off, so those options refuse them as curl does.</param>
    /// <param name="actsAsNtlmBuild">Whether to read the arguments as a curl built with NTLM does.</param>
    /// <returns>As the overload without <paramref name="extensionOptions"/> returns.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static CommandLineParseResult Parse(IReadOnlyList<string> arguments, Func<string, bool> pathExists, IPasswordPrompt passwordPrompt, IDataFileReader dataFileReader, DefaultConfigFileSearch defaultConfigFileSearch, bool isWindows, Func<string, string?> readEnvironmentVariable, bool actsAsQuicBuild, bool actsAsEchBuild, bool actsAsCAresBuild, IReadOnlyList<CommandLineExtensionOption> extensionOptions, bool knowsPortOnlyOptions = true, IReadOnlyList<string>? extensionSchemes = null, bool actsAsNtlmBuild = false)
    {
        ArgumentNullException.ThrowIfNull(defaultConfigFileSearch);
        ArgumentNullException.ThrowIfNull(extensionOptions);

        return Parse(arguments, pathExists, passwordPrompt, dataFileReader, defaultConfigFileSearch.CandidatePaths(), isWindows, readEnvironmentVariable, actsAsQuicBuild, actsAsEchBuild, actsAsCAresBuild, actsAsNtlmBuild, extensionOptions, knowsPortOnlyOptions, extensionSchemes ?? []);
    }

    private static CommandLineParseResult Parse(IReadOnlyList<string> arguments, Func<string, bool> pathExists, IPasswordPrompt passwordPrompt, IDataFileReader dataFileReader, IReadOnlyList<string> defaultConfigFileCandidates, bool isWindows) =>
        Parse(arguments, pathExists, passwordPrompt, dataFileReader, defaultConfigFileCandidates, isWindows, ProcessEnvironmentVariable, actsAsQuicBuild: false, actsAsEchBuild: false, actsAsCAresBuild: false, actsAsNtlmBuild: false, extensionOptions: [], knowsPortOnlyOptions: true, extensionSchemes: []);

    private static CommandLineParseResult Parse(IReadOnlyList<string> arguments, Func<string, bool> pathExists, IPasswordPrompt passwordPrompt, IDataFileReader dataFileReader, IReadOnlyList<string> defaultConfigFileCandidates, bool isWindows, Func<string, string?> readEnvironmentVariable, bool actsAsQuicBuild, bool actsAsEchBuild, bool actsAsCAresBuild, bool actsAsNtlmBuild, IReadOnlyList<CommandLineExtensionOption> extensionOptions, bool knowsPortOnlyOptions, IReadOnlyList<string> extensionSchemes)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(pathExists);
        ArgumentNullException.ThrowIfNull(passwordPrompt);
        ArgumentNullException.ThrowIfNull(dataFileReader);
        ArgumentNullException.ThrowIfNull(readEnvironmentVariable);

        CommandLineOptions options = CreateOptions(isWindows, readEnvironmentVariable, actsAsQuicBuild, actsAsEchBuild, actsAsCAresBuild, actsAsNtlmBuild, extensionOptions);
        options.KnowsPortOnlyOptions = knowsPortOnlyOptions;
        options.ExtensionSchemes = extensionSchemes;
        if (!SkipsDefaultConfigFile(arguments))
        {
            ConfigFileApplier.ApplyDefaultFile(options, defaultConfigFileCandidates, pathExists, dataFileReader);
        }

        return arguments.Count == 0 && options.Urls.Count == 0 && !options.UrlsEndAtBlankUrl
            ? CommandLineParseResult.RefusedEmpty(options)
            : ParseArguments(options, arguments, pathExists, passwordPrompt, dataFileReader);
    }

    /// <summary>Creates the options a parse starts from: the build it acts as, the run's environment and the extensions' options by name.</summary>
    private static CommandLineOptions CreateOptions(bool isWindows, Func<string, string?> readEnvironmentVariable, bool actsAsQuicBuild, bool actsAsEchBuild, bool actsAsCAresBuild, bool actsAsNtlmBuild, IReadOnlyList<CommandLineExtensionOption> extensionOptions) =>
        new() { ActsAsWindowsSchannelBuild = isWindows, ActsAsQuicBuild = actsAsQuicBuild, ActsAsEchBuild = actsAsEchBuild, ActsAsCAresBuild = actsAsCAresBuild, ActsAsNtlmBuild = actsAsNtlmBuild, ReadEnvironmentVariable = readEnvironmentVariable, ExtensionOptions = extensionOptions.ToDictionary(option => option.LongName, StringComparer.Ordinal) };

    /// <summary>
    /// Reads <paramref name="arguments"/> into <paramref name="options"/>, which may already hold the
    /// default config file's settings, stopping at the first refusal or at <c>-V</c>, <c>-M</c> or <c>-h</c>.
    /// </summary>
    private static CommandLineParseResult ParseArguments(CommandLineOptions options, IReadOnlyList<string> arguments, Func<string, bool> pathExists, IPasswordPrompt passwordPrompt, IDataFileReader dataFileReader)
    {
        ArgumentReader reader = new(arguments, pathExists, dataFileReader);
        while (reader.TryTakeNext(out string argument))
        {
            CommandLineOptions group = options.CurrentGroup;
            CommandLineRefusal? refusal = reader.OptionsEnded
                ? AddPositionalUrl(group, argument, reader)
                : ParseArgument(group, argument, reader);
            if (refusal is not null)
            {
                return CommandLineParseResult.Refused(refusal, options);
            }

            if (options.InformationRequested)
            {
                return CommandLineParseResult.InformationRequested(options);
            }
        }

        foreach (CommandLineOptions group in options.Groups)
        {
            group.ReadMissingPasswords(passwordPrompt);
            CaCertificateEnvironment.Apply(group);
        }

        return Finish(options);
    }

    /// <summary>
    /// Whether curl 8.21.0 skips its default config file: when the first argument starts with <c>-q</c>
    /// (so <c>-q</c>, <c>-qs</c> and <c>-qV</c> all do) or is exactly <c>--disable</c> (not <c>--disable=x</c>
    /// or <c>--no-disable</c>), as its <c>operate</c> checks; measured 2026-09-27.
    /// </summary>
    private static bool SkipsDefaultConfigFile(IReadOnlyList<string> arguments) =>
        arguments.Count > 0
        && ((arguments[0] ?? string.Empty).StartsWith("-q", StringComparison.Ordinal) || arguments[0] == "--disable");

    /// <summary>
    /// Checks each option group once the command line is all read, as curl 8.21.0 does while setting
    /// up that group's transfers: a group is refused when it names no URL, when it asks for a
    /// multipart form post and a <c>-d</c> body both, or when it pairs a <c>-C</c> byte offset with either.
    /// A refused first group refuses the command line;
    /// a later one is accepted with the groups before it and <see cref="CommandLineParseResult.RefusalAfterGroups"/>,
    /// as curl runs those groups first (measured 2026-09-28, BL-508 Notes). Once a blank URL in <c>.curlrc</c> has ended a
    /// group's URLs, curl 8.24.0 sets up the next group but runs neither it nor any after it (measured, STD-639, BL-7502).
    /// </summary>
    private static CommandLineParseResult Finish(CommandLineOptions options)
    {
        CommandLineRefusal? refusal = TransferSetupRefusal(options);
        if (refusal is not null)
        {
            return CommandLineParseResult.Refused(refusal, options);
        }

        for (int group = 1; group < options.Groups.Count; group++)
        {
            refusal = TransferSetupRefusal(options.Groups[group]);
            if (refusal is not null)
            {
                return CommandLineParseResult.Accepted(options, group, refusal);
            }

            if (options.Groups[group - 1].UrlsEndAtBlankUrl)
            {
                return CommandLineParseResult.Accepted(options, group, null);
            }
        }

        return CommandLineParseResult.Accepted(options, options.Groups.Count, null);
    }

    /// <summary>The refusal curl 8.21.0 meets setting up <paramref name="group"/>'s transfers; <see langword="null"/> when there is none.</summary>
    private static CommandLineRefusal? TransferSetupRefusal(CommandLineOptions group)
    {
        if (group.Urls.Count == 0)
        {
            return CommandLineRefusal.NoUrlSpecified();
        }

        return group.RemoteHeaderName && group.ResumeFromOutputSize
            ? CommandLineRefusal.ContinueAtWithRemoteHeaderName()
            : BodyRefusal(group);
    }

    /// <summary>The refusal curl 8.21.0 meets for a group's form post, <c>-d</c> body and <c>-C</c> offset; <see langword="null"/> when there is none.</summary>
    private static CommandLineRefusal? BodyRefusal(CommandLineOptions group)
    {
        bool formPost = group.HttpMethodSelected == SelectedHttpMethod.MultipartFormPost;
        if (formPost && group.PostData is not null)
        {
            return RefuseFormAndDataBoth(group);
        }

        return group.ResumeFrom > 0 || group.ResumeFromOutputSize ? ContinueAtWithBodyRefusal(group, formPost) : null;
    }

    /// <summary>
    /// Refuses a <c>-C</c> byte offset or <c>-C -</c> beside a <c>-F</c> form or a <c>-d</c> body sent as a POST, as
    /// curl 8.21.0 does; <see langword="null"/> when there is neither, or <c>-G</c> sends the body as the query.
    /// </summary>
    private static CommandLineRefusal? ContinueAtWithBodyRefusal(CommandLineOptions group, bool formPost)
    {
        if (formPost)
        {
            return CommandLineRefusal.ContinueAtWithBody(group.ErrorsHidden);
        }

        return group.PostData is not null && !group.DataInQuery
            ? CommandLineRefusal.ContinueAtWithBody(group.ErrorsHidden)
            : null;
    }

    /// <summary>
    /// Refuses a multipart form post that also has a <c>-d</c> body, after curl's warning naming the
    /// body's method: <c>GET</c> when <c>-G</c> sends it as the query, else <c>POST</c>.
    /// </summary>
    private static CommandLineRefusal RefuseFormAndDataBoth(CommandLineOptions group)
    {
        SelectedHttpMethod dataMethod = group.DataInQuery ? SelectedHttpMethod.Get : SelectedHttpMethod.Post;
        IReadOnlyList<string> warningLines = group.Silent
            ? []
            : CommandLineWarning.OnlyOneRequestMethod(dataMethod, SelectedHttpMethod.MultipartFormPost);
        return CommandLineRefusal.FormAndDataBoth(warningLines);
    }

    private static CommandLineRefusal? ParseArgument(CommandLineOptions options, string argument, ArgumentReader reader)
    {
        if (argument == EndOfOptions)
        {
            reader.OptionsEnded = true;
            return null;
        }

        if (argument.StartsWith(EndOfOptions, StringComparison.Ordinal))
        {
            return ParseLong(options, argument, reader);
        }

        if (argument.StartsWith('-'))
        {
            return ParseShortBundle(options, argument, reader);
        }

        return AddPositionalUrl(options, argument, reader);
    }

    /// <summary>
    /// Adds a non-option argument as a URL. One that starts with <c>@</c> names a URL-list file and is
    /// applied as <c>--url @file</c> is, as curl 8.13 and later hand every non-option argument to
    /// <c>--url</c>'s parser (BL-4907); a missing file is refused naming the argument as typed.
    /// </summary>
    private static CommandLineRefusal? AddPositionalUrl(CommandLineOptions options, string argument, ArgumentReader reader)
    {
        if (argument.Length == 0)
        {
            return CommandLineRefusal.BlankArgument(string.Empty);
        }

        if (argument[0] == '@')
        {
            _ = CommandLineOptionTable.TryFindLong("url", out CommandLineOption? url);
            return url!.Apply(options, argument, argument, reader.PathExists, reader.DataFileReader);
        }

        return options.AddUrl(argument, argument);
    }

    /// <summary>
    /// Finds a long option in the table, except that when <see cref="CommandLineOptions.KnowsPortOnlyOptions"/>
    /// is <see langword="false"/> the options only Curl has (<see cref="CommandLineOptionTable.PortOnlyLongNames"/>)
    /// are not found, so the parser refuses each as curl refuses an unknown option (BL-4937).
    /// </summary>
    private static bool TryFindLongOption(CommandLineOptions options, string longName, [NotNullWhen(true)] out CommandLineOption? option)
    {
        if (!options.KnowsPortOnlyOptions && CommandLineOptionTable.PortOnlyLongNames.Contains(longName))
        {
            option = null;
            return false;
        }

        return CommandLineOptionTable.TryFindLong(longName, out option);
    }

    private static CommandLineRefusal? ParseLong(CommandLineOptions options, string argument, ArgumentReader reader)
    {
        string nameAndValue = argument[EndOfOptions.Length..];
        int equals = nameAndValue.IndexOf('=', StringComparison.Ordinal);
        string longName = equals >= 0 ? nameAndValue[..equals] : nameAndValue;
        string? attachedValue = equals >= 0 ? nameAndValue[(equals + 1)..] : null;
        options.FirstOptionOfArgument = true;
        if (TryFindLongOption(options, longName, out CommandLineOption? option))
        {
            return ApplyLong(options, option, argument, attachedValue, reader);
        }

        return options.ExtensionOptions.TryGetValue(longName, out CommandLineExtensionOption? extensionOption)
            ? ApplyExtensionOption(options, extensionOption, argument, attachedValue, reader)
            : ParseUnlistedLong(options, argument, longName, attachedValue, reader);
    }

    /// <summary>
    /// Records an extension's long option (ADR-1006) in <see cref="CommandLineOptions.ExtensionOptionValues"/>:
    /// a flag as the empty string (any attached value ignored, as for curl's own flags), and an option that
    /// takes a value with the attached value or else the next argument, refused as curl refuses a missing one.
    /// </summary>
    private static CommandLineRefusal? ApplyExtensionOption(CommandLineOptions options, CommandLineExtensionOption option, string argument, string? attachedValue, ArgumentReader reader)
    {
        return option.CommandLineOnly && options.ReadingConfigFile
            ? CommandLineRefusal.CommandLineOnlyOption(argument)
            : RecordExtensionOption(options, option, argument, attachedValue, reader);
    }

    /// <summary>Records an extension option's value as <see cref="ApplyExtensionOption"/> describes.</summary>
    private static CommandLineRefusal? RecordExtensionOption(CommandLineOptions options, CommandLineExtensionOption option, string argument, string? attachedValue, ArgumentReader reader)
    {
        if (!option.TakesValue)
        {
            options.SetExtensionOptionValue(option.LongName, string.Empty);
            return null;
        }

        string? value = attachedValue ?? (reader.TryTakeNext(out string next) ? next : null);
        if (value is null)
        {
            return CommandLineRefusal.RequiresParameter(argument);
        }

        options.SetExtensionOptionValue(option.LongName, value);
        return null;
    }

    /// <summary>
    /// Reports whether <paramref name="longName"/> (without its <c>--</c>) is the long name of one of curl's own
    /// options, which an extension option may not take (ADR-1006).
    /// </summary>
    /// <param name="longName">The long name.</param>
    /// <returns><see langword="true"/> when curl has an option of that name.</returns>
    public static bool IsCurlLongOption(string longName)
    {
        ArgumentNullException.ThrowIfNull(longName);
        return CommandLineOptionTable.TryFindLong(longName, out _);
    }

    /// <summary>
    /// Applies a long option found in the table: a subject row reads its subject, a flag ignores any
    /// attached value (<c>--silent=x</c>), and a value row takes the attached value or else the next argument.
    /// </summary>
    private static CommandLineRefusal? ApplyLong(CommandLineOptions options, CommandLineOption option, string argument, string? attachedValue, ArgumentReader reader)
    {
        if (option.TakesSubject)
        {
            return ApplySubject(options, option, argument, attachedValue, reader);
        }

        if (!option.TakesValue)
        {
            return option.Apply(options, string.Empty, argument, reader.PathExists, reader.DataFileReader);
        }

        return attachedValue is not null
            ? option.Apply(options, attachedValue, argument, reader.PathExists, reader.DataFileReader)
            : ApplyNextArgument(options, option, argument, reader);
    }

    /// <summary>
    /// Reads a long name that is not in the table as <c>--no-&lt;name&gt;</c>: it turns off a
    /// negatable flag (any attached value ignored) unless the row refuses that, is refused as not reversible for any other row,
    /// and, when there is no <c>no-</c> or no row after it, is refused by <see cref="RefuseUnlistedName"/>. Checked before a value is
    /// taken, so <c>--no-output</c> as the last argument is refused as not reversible.
    /// </summary>
    private static CommandLineRefusal? ParseNegatedLong(CommandLineOptions options, string argument, string longName, ArgumentReader reader)
    {
        if (!longName.StartsWith(NegationPrefix, StringComparison.Ordinal))
        {
            return RefuseUnlistedName(argument);
        }

        string negatedName = longName[NegationPrefix.Length..];
        if (!TryFindLongOption(options, negatedName, out CommandLineOption? option))
        {
            return NegateExtensionFlag(options, argument, negatedName);
        }

        if (option.Negate is null)
        {
            return CommandLineRefusal.CannotBeReversed(argument);
        }

        return option.Negate(options, string.Empty, argument, reader.PathExists, reader.DataFileReader);
    }

    /// <summary>
    /// Reads <c>--no-&lt;name&gt;</c> for an extension flag (BL-4949): turns the flag off, so one set in a config file can
    /// be switched off per run; refuses it as unknown when the name is no extension flag.
    /// </summary>
    private static CommandLineRefusal? NegateExtensionFlag(CommandLineOptions options, string argument, string flagName)
    {
        if (!options.ExtensionOptions.TryGetValue(flagName, out CommandLineExtensionOption? flag) || flag.TakesValue)
        {
            return RefuseUnlistedName(argument);
        }

        options.RemoveExtensionOptionValue(flag.LongName);
        return null;
    }

    /// <summary>
    /// Refuses a long name <see cref="CommandLineOptionTable"/> has no row for as an unknown option. Every
    /// name curl 8.21.0 knows (<see cref="CurlOptionAliasTable"/>) has a row (BL-1135, BL-1421), so such a
    /// name is never one curl knows and ADR-0137's "installed libcurl does not support this" refusal comes
    /// from the row, never from here; <c>CommandLineUnimplementedOptionTests</c> fails should a row for
    /// one ever be removed.
    /// </summary>
    private static CommandLineRefusal RefuseUnlistedName(string argument) =>
        CommandLineRefusal.UnknownOption(argument);

    /// <summary>
    /// Refuses a short letter <see cref="CommandLineOptionTable"/> has no row for, spelled as the whole
    /// argument, as an unknown option. Every one of curl 8.21.0's letters has a row (BL-1421), so such a
    /// letter is never one curl knows; <c>CommandLineUnimplementedOptionTests</c> fails should a row for
    /// one ever be removed.
    /// </summary>
    private static CommandLineRefusal RefuseUnlistedLetter(string argument) =>
        CommandLineRefusal.UnknownOption(argument);

    /// <summary>Reads a long name that is not in the table: as <c>--expand-&lt;name&gt;</c>, or else as <c>--no-&lt;name&gt;</c>.</summary>
    private static CommandLineRefusal? ParseUnlistedLong(CommandLineOptions options, string argument, string longName, string? attachedValue, ArgumentReader reader) =>
        longName.StartsWith(ExpansionPrefix, StringComparison.Ordinal)
            ? ParseExpandedLong(options, argument, longName[ExpansionPrefix.Length..], attachedValue, reader)
            : ParseNegatedLong(options, argument, longName, reader);

    /// <summary>
    /// Reads <c>--expand-&lt;name&gt;</c> as curl 8.21.0's <c>getparameter</c> does: the option
    /// <c>&lt;name&gt;</c>, its value first expanded by <see cref="VariableExpansion"/>. The value is the
    /// attached one or the next argument; when there is one, an option that takes no value is refused
    /// with <see cref="CommandLineRefusal.VariableExpansionFailure"/> (<c>--expand-silent x</c> is refused,
    /// <c>--expand-silent</c> as the last argument turns <c>-s</c> on). <c>--no-expand-</c> and
    /// <c>--expand-no-</c> spellings are unknown options, as <c>no-</c> is looked for first and only once.
    /// </summary>
    private static CommandLineRefusal? ParseExpandedLong(CommandLineOptions options, string argument, string longName, string? attachedValue, ArgumentReader reader)
    {
        if (!TryFindLongOption(options, longName, out CommandLineOption? option))
        {
            return RefuseUnlistedName(argument);
        }

        string? template = attachedValue ?? reader.PeekNext();
        if (template is null)
        {
            return option.TakesValue
                ? CommandLineRefusal.RequiresParameter(argument)
                : option.Apply(options, string.Empty, argument, reader.PathExists, reader.DataFileReader);
        }

        return option.TakesValue
            ? ApplyExpandedValue(options, option, argument, template, attachedValue is null, reader)
            : CommandLineRefusal.VariableExpansionFailure(argument, null, options.ErrorsHidden);
    }

    /// <summary>
    /// Expands <paramref name="template"/> and applies the result, first taking the next argument when
    /// <paramref name="valueIsNextArgument"/> and the expansion was not refused.
    /// </summary>
    private static CommandLineRefusal? ApplyExpandedValue(CommandLineOptions options, CommandLineOption option, string argument, string template, bool valueIsNextArgument, ArgumentReader reader)
    {
        CommandLineRefusal? refusal = VariableExpansion.Expand(options, template, argument, out string value);
        if (refusal is not null)
        {
            return refusal;
        }

        if (valueIsNextArgument)
        {
            reader.TryTakeNext(out _);
        }

        return option.Apply(options, value, argument, reader.PathExists, reader.DataFileReader);
    }

    private static CommandLineRefusal? ParseShortBundle(CommandLineOptions options, string argument, ArgumentReader reader)
    {
        if (argument.Length == 1)
        {
            return CommandLineRefusal.UnknownOption(argument);
        }

        for (int letter = 1; letter < argument.Length; letter++)
        {
            if (ApplyBundleLetterEndsBundle(options, argument, letter, reader, out CommandLineRefusal? refusal))
            {
                return refusal;
            }
        }

        return null;
    }

    /// <summary>
    /// Applies the option letter at <paramref name="letter"/> in a short-option bundle. Returns
    /// <see langword="true"/> when the bundle ends there: an unknown letter, a letter that takes the
    /// rest of the bundle or the next argument, or a flag that ends it; <paramref name="refusal"/> is
    /// then its outcome.
    /// </summary>
    private static bool ApplyBundleLetterEndsBundle(CommandLineOptions options, string argument, int letter, ArgumentReader reader, out CommandLineRefusal? refusal)
    {
        if (!CommandLineOptionTable.TryFindShort(argument[letter], out CommandLineOption? option))
        {
            refusal = RefuseUnlistedLetter(argument);
            return true;
        }

        options.FirstOptionOfArgument = letter == 1;

        if (option.TakesSubject)
        {
            refusal = ApplySubjectLetter(options, option, argument, letter, reader);
            return true;
        }

        if (option.TakesValue)
        {
            refusal = ApplyRestOfBundle(options, option, argument, argument[(letter + 1)..], reader);
            return true;
        }

        return ApplyFlagLetterEndsBundle(options, option, argument, reader, out refusal);
    }

    /// <summary>
    /// Applies a flag letter of a bundle and says whether the bundle ends there: on a refusal, or
    /// after <c>-V</c> or <c>-M</c>, which end the bundle as they end the command line (<c>curl -Vo</c> prints the version),
    /// or after a <see cref="CommandLineOption.EndsBundle"/> letter (<c>curl -2s</c> is <c>-2</c> alone).
    /// A <see cref="CommandLineOption.ShortNameTurnsOff"/> letter (<c>-N</c>) turns its flag off.
    /// </summary>
    private static bool ApplyFlagLetterEndsBundle(CommandLineOptions options, CommandLineOption option, string argument, ArgumentReader reader, out CommandLineRefusal? refusal)
    {
        CommandLineOptionApplier apply = option.ShortNameTurnsOff ? option.Negate! : option.Apply;
        refusal = apply(options, string.Empty, argument, reader.PathExists, reader.DataFileReader);
        return refusal is not null || options.InformationRequested || option.EndsBundle;
    }

    /// <summary>
    /// Applies a <see cref="CommandLineOption.Subject"/> letter (<c>-h</c>) of a bundle: as the last letter
    /// it reads the next argument as its subject; before other letters it ends the bundle having applied
    /// nothing, as curl 8.21.0 reads <c>-hv</c>.
    /// </summary>
    private static CommandLineRefusal? ApplySubjectLetter(CommandLineOptions options, CommandLineOption option, string argument, int letter, ArgumentReader reader) =>
        letter == argument.Length - 1
            ? ApplySubject(options, option, argument, null, reader)
            : null;

    /// <summary>
    /// Applies a <see cref="CommandLineOption.Subject"/> row with its attached value, or else the next
    /// argument, taken, or else an empty subject.
    /// </summary>
    private static CommandLineRefusal? ApplySubject(CommandLineOptions options, CommandLineOption option, string argument, string? attachedValue, ArgumentReader reader)
    {
        string subject = attachedValue ?? (reader.TryTakeNext(out string next) ? next : string.Empty);
        return option.Apply(options, subject, argument, reader.PathExists, reader.DataFileReader);
    }

    /// <summary>
    /// Applies a value letter's value: the rest of its bundle (<c>-ofile</c>), or, when nothing follows
    /// the letter, the next argument.
    /// </summary>
    private static CommandLineRefusal? ApplyRestOfBundle(CommandLineOptions options, CommandLineOption option, string argument, string restOfBundle, ArgumentReader reader) =>
        restOfBundle.Length > 0
            ? option.Apply(options, restOfBundle, argument, reader.PathExists, reader.DataFileReader)
            : ApplyNextArgument(options, option, argument, reader);

    private static CommandLineRefusal? ApplyNextArgument(CommandLineOptions options, CommandLineOption option, string argument, ArgumentReader reader) =>
        reader.TryTakeNext(out string value)
            ? option.Apply(options, value, argument, reader.PathExists, reader.DataFileReader)
            : CommandLineRefusal.RequiresParameter(argument);

    /// <summary>
    /// Applies one line of a <c>-K</c> file as curl 8.21.0's <c>getparameter</c> does: an option that
    /// starts with <c>-</c> but not <c>--</c> is a bundle of short letters, any other is a long name with
    /// or without its <c>--</c> (so <c>--no-</c> and <c>--name=value</c> work as on the command line), and
    /// <paramref name="parameter"/> is the one argument that may follow it. A non-empty parameter the
    /// option does not take is refused with <see cref="CommandLineRefusal.UnusedConfigFileParameter"/>.
    /// </summary>
    /// <param name="options">The options being filled in.</param>
    /// <param name="option">The option as written on the line.</param>
    /// <param name="parameter">The line's parameter, or <see langword="null"/> when it has none.</param>
    /// <param name="pathExists">The parse's path-existence check.</param>
    /// <param name="dataFileReader">The parse's data file reader.</param>
    /// <returns><see langword="null"/> when the line was applied; otherwise why it was refused.</returns>
    internal static CommandLineRefusal? ApplyConfigFileLine(CommandLineOptions options, string option, string? parameter, Func<string, bool> pathExists, IDataFileReader dataFileReader)
    {
        ArgumentReader reader = new(parameter is null ? [] : [parameter], pathExists, dataFileReader);
        bool readingEnclosingConfigFile = options.ReadingConfigFile;
        options.ReadingConfigFile = true;
        CommandLineRefusal? refusal = ParseConfigFileOption(options.CurrentGroup, option, reader);
        options.ReadingConfigFile = readingEnclosingConfigFile;

        // curl 8.21.0 ignores version and manual in a -K file: a file of either alone reports no URL.
        // It prints the page for help there and carries on, so the console prints that page first.
        options.MoveConfigFileInformationRequests();
        return refusal is null && !string.IsNullOrEmpty(parameter) && reader.TryTakeNext(out _)
            ? CommandLineRefusal.UnusedConfigFileParameter(option)
            : refusal;
    }

    /// <summary>Reads a <c>-K</c> file line's option as a short bundle when it starts with one <c>-</c>, else as a long name.</summary>
    private static CommandLineRefusal? ParseConfigFileOption(CommandLineOptions options, string option, ArgumentReader reader)
    {
        if (option.StartsWith(EndOfOptions, StringComparison.Ordinal))
        {
            return ParseLong(options, option, reader);
        }

        return option.StartsWith('-')
            ? ParseShortBundle(options, option, reader)
            : ParseLong(options, EndOfOptions + option, reader);
    }

    /// <summary>Reports whether a file or a directory exists at <paramref name="path"/>, as curl's check does.</summary>
    public static bool PathExistsOnDisk(string path) => PathExistsOnDisk(path, PathAsGivenFiles.ForProcess);

    // A path the kernel is given as it stands is looked up as stat() does it, links followed (ADR-2007).
    internal static bool PathExistsOnDisk(string path, PathAsGivenFiles files) => files.NeedsKernel(path)
        ? files.FileExists(path) || files.DirectoryExists(path)
        : PathExistsFollowingLinks(path, LinkTargetOnDisk);

    /// <summary>The target the symbolic link at <paramref name="path"/> names, as written, or <see langword="null"/> when it is not a link.</summary>
    public static string? LinkTargetOnDisk(string path) => new FileInfo(path).LinkTarget;

    /// <summary>The most links followed before a chain counts as a loop, as the operating system's own limit.</summary>
    private const int MaximumLinksFollowed = 40;

    /// <summary>
    /// Reports whether <paramref name="path"/> exists as <c>stat()</c> sees it: a symbolic link counts only when the
    /// path it finally leads to exists, so a dangling link or a link loop does not (an option naming one is
    /// "does not exist", as in curl). Each link is followed by hand, because
    /// <c>ResolveLinkTarget(returnFinalTarget: true)</c> answers with the last link when its target is missing.
    /// </summary>
    /// <param name="path">The path to look for.</param>
    /// <param name="readLinkTarget">Gives the target a link names as written, or <see langword="null"/> for a path that is not one.</param>
    public static bool PathExistsFollowingLinks(string path, Func<string, string?> readLinkTarget) =>
        PathExistsFollowingLinks(path, readLinkTarget, OperatingSystem.IsWindows());

    /// <summary><see cref="PathExistsFollowingLinks(string, Func{string, string})"/> with the chosen platform's rules.</summary>
    /// <param name="path">The path to look for.</param>
    /// <param name="readLinkTarget">Gives the target a link names as written, or <see langword="null"/> for a path that is not one.</param>
    /// <param name="runsOnWindows">Whether a spelling of <c>NUL</c> names the null device, which exists (<see cref="WindowsNullDevice"/>).</param>
    /// <returns><see langword="true" /> when something is there.</returns>
    public static bool PathExistsFollowingLinks(string path, Func<string, string?> readLinkTarget, bool runsOnWindows) =>
        (runsOnWindows && WindowsNullDevice.IsNamedBy(path, Directory.Exists)) || LinkedPathExists(path, readLinkTarget);

    private static bool LinkedPathExists(string path, Func<string, string?> readLinkTarget)
    {
        string current = path;
        for (int linksFollowed = 0; linksFollowed < MaximumLinksFollowed; linksFollowed++)
        {
            if (!Path.Exists(current))
            {
                return false;
            }

            string? target = readLinkTarget(current);
            if (target is null)
            {
                return true;
            }

            // A relative target is read from the link's own folder: ".." of the link's full path, which a root keeps as itself.
            current = Path.GetFullPath(Path.Combine(Path.GetFullPath(current), "..", target));
        }

        return false;
    }
    /// <summary>
    /// Walks the arguments in order, remembers whether <c>--</c> has ended option parsing, and
    /// carries the path-existence check and the data file reader the appliers are given.
    /// </summary>
    private sealed class ArgumentReader(IReadOnlyList<string> arguments, Func<string, bool> pathExists, IDataFileReader dataFileReader)
    {
        private int next;

        public Func<string, bool> PathExists => pathExists;

        public IDataFileReader DataFileReader => dataFileReader;

        public bool OptionsEnded { get; set; }

        /// <summary>The next argument, not taken; <see langword="null"/> when none is left.</summary>
        public string? PeekNext() => next == arguments.Count ? null : arguments[next] ?? string.Empty;

        public bool TryTakeNext(out string argument)
        {
            if (next == arguments.Count)
            {
                argument = string.Empty;
                return false;
            }

            argument = arguments[next++] ?? string.Empty;
            return true;
        }
    }
}
