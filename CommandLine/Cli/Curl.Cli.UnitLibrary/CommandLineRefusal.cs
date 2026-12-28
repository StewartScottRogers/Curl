using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Cli;

/// <summary>
/// Why the command line was refused: the lines curl prints on standard error,
/// <c>curl: option &lt;spelled&gt;: &lt;reason&gt;</c> (or, for <see cref="NoUrlSpecified"/>,
/// <c>curl: (2) no URL specified</c>) followed by <see cref="TryHelpLine"/>, or, for <see cref="EmptyCommandLine"/>,
/// <see cref="TryHelpLine"/> alone, with the error lines curl printed on the way in front
/// (one for <see cref="FileDoesNotExist"/>, <see cref="ContinueAtExclusiveWithRange"/> and
/// <see cref="DataFileUnreadable"/>, any number for a refusal met inside a <c>-K</c> file), and the
/// exit code, which is <see cref="CurlExitCode.FailedInit"/>
/// (curl's <c>CURLE_FAILED_INIT</c>, exit 2; see <see href="https://curl.se/libcurl/c/libcurl-errors.html"/>)
/// for every refusal but a file that cannot be read (<see cref="DataFileUnreadable"/>,
/// <see cref="ConfigFileUnreadable"/>), which is <see cref="CurlExitCode.ReadError"/> (26), and an unknown
/// <c>--proto-default</c> scheme (<see cref="UnsupportedProtocol"/>), which is <see cref="CurlExitCode.UnsupportedProtocol"/> (1).
/// It writes nothing itself; the console layer writes the lines and chooses the newline.
/// </summary>
/// <remarks>
/// The message texts were checked byte for byte against the local curl 8.21.0 on 2026-09-26, and the empty
/// command line's against curl 8.22.0 on 2026-10-22; none differs from curl's bytes (ADR-0762 is superseded).
/// </remarks>
public sealed class CommandLineRefusal
{
    /// <summary>The last line of every refusal, and the only line of <see cref="EmptyCommandLine"/>, exactly as curl prints it.</summary>
    public const string TryHelpLine = "curl: try 'curl --help' or 'curl --manual' for more information";

    /// <summary>The first line of <see cref="NoUrlSpecified"/>.</summary>
    private const string NoUrlSpecifiedLine = "curl: (2) no URL specified";

    /// <summary>The reason curl gives for an option it does not know.</summary>
    private const string UnknownOptionReason = "is unknown";

    /// <summary>The reason a config file line gives for an extension option that only works on the command line.</summary>
    private const string CommandLineOnlyReason = "cannot be used in a config file";

    /// <summary>The reason curl gives for a file it cannot read.</summary>
    private const string ReadErrorReason = "error encountered when reading a file";

    /// <summary>The deepest <c>-K</c> nesting curl 8.21.0 reads: <c>CONFIG_MAX_LEVELS</c>.</summary>
    internal const int MaximumConfigFileDepth = 5;

    private CommandLineRefusal(CurlExitCode exitCode, IReadOnlyList<string> errorLines, string spelledOption, string reason, bool echoesConfigFileText = false)
    {
        ExitCode = exitCode;
        EchoesConfigFileText = echoesConfigFileText;
        ErrorLines = errorLines;
        Reason = reason;
        StandardErrorLines = [.. errorLines, $"curl: option {spelledOption}: {reason}", TryHelpLine];
    }

    private CommandLineRefusal(CurlExitCode exitCode, IReadOnlyList<string> errorLines, IReadOnlyList<string> standardErrorLines, bool foundAtTransferSetup = false, bool echoesConfigFileText = false)
    {
        ExitCode = exitCode;
        ErrorLines = errorLines;
        Reason = string.Empty;
        StandardErrorLines = standardErrorLines;
        FoundAtTransferSetup = foundAtTransferSetup;
        EchoesConfigFileText = echoesConfigFileText;
    }

    private CommandLineRefusal(string tryHelpLine)
    {
        ExitCode = CurlExitCode.FailedInit;
        ErrorLines = [];
        Reason = string.Empty;
        StandardErrorLines = [tryHelpLine];
    }

    /// <summary>
    /// The exit code curl returns for the refused command line: <see cref="CurlExitCode.FailedInit"/>,
    /// <see cref="CurlExitCode.ReadError"/> when a file could not be read, or <see cref="CurlExitCode.UnsupportedProtocol"/>
    /// for <see cref="UnsupportedProtocol"/>.
    /// </summary>
    public CurlExitCode ExitCode { get; }

    /// <summary>
    /// The lines to write to standard error, without line terminators: two, the warning's (or none) for
    /// <see cref="FormAndDataBoth"/>, one for <see cref="EmptyCommandLine"/>, or three for
    /// <see cref="FileDoesNotExist"/>, <see cref="ContinueAtExclusiveWithRange"/> and
    /// <see cref="DataFileUnreadable"/> when errors are not hidden, and more for a refusal met inside
    /// a <c>-K</c> file.
    /// </summary>
    public IReadOnlyList<string> StandardErrorLines { get; }

    /// <summary>
    /// <see langword="true"/> for the refusals curl 8.21.0 meets while setting up the transfers,
    /// after it has read the whole command line and printed
    /// <see cref="CommandLineParseResult.NotedDefaultConfigFile"/>'s note:
    /// <see cref="NoUrlSpecified"/>, <see cref="FormAndDataBoth"/> and <see cref="ContinueAtWithBody"/>. <see langword="false"/> for
    /// every other refusal, which curl meets while reading the command line and prints before the
    /// note (measured 2026-09-27, BL-352).
    /// </summary>
    public bool FoundAtTransferSetup { get; }

    /// <summary>
    /// <see langword="true"/> when <see cref="StandardErrorLines"/> echo a config file's text, which curl
    /// writes as the file's bytes (UTF-8): a refused config file line
    /// (<see cref="ConfigFileOptionRefused"/>). <see langword="false"/> when they echo only command-line
    /// text, which curl writes as UTF-8 on every platform (ADR-1542).
    /// </summary>
    public bool EchoesConfigFileText { get; }

    /// <summary>
    /// The lines of <see cref="StandardErrorLines"/> curl prints as error messages before the
    /// <c>curl: option &lt;spelled&gt;: &lt;reason&gt;</c> line; empty when there are none.
    /// </summary>
    internal IReadOnlyList<string> ErrorLines { get; }

    /// <summary>
    /// The reason in the <c>curl: option &lt;spelled&gt;: &lt;reason&gt;</c> line, such as
    /// <c>is unknown</c>; empty for <see cref="NoUrlSpecified"/> and <see cref="EmptyCommandLine"/>,
    /// which have no such line.
    /// </summary>
    internal string Reason { get; }

    /// <summary>Gets a value indicating whether this is <see cref="NoUrlSpecified" />, after which curl still writes the <c>--libcurl</c> file.</summary>
    public bool IsNoUrlSpecified => StandardErrorLines.Contains(NoUrlSpecifiedLine);

    /// <summary>Refuses an option name that is not in the option table.</summary>
    /// <param name="spelledOption">The whole argument as typed.</param>
    /// <returns>A refusal reading <c>is unknown</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="spelledOption"/> is <see langword="null"/>.</exception>
    public static CommandLineRefusal UnknownOption(string spelledOption) =>
        Create(spelledOption, UnknownOptionReason);

    /// <summary>
    /// Refuses <c>--no-&lt;name&gt;</c> where the option named is in the table but curl does not let
    /// it be negated: a value option, or a flag that is not a <see cref="CommandLineOption.NegatableFlag"/>.
    /// </summary>
    /// <param name="spelledOption">The whole argument as typed, such as <c>--no-output</c> or <c>--no-output=x</c>.</param>
    /// <returns>A refusal reading <c>the given option cannot be reversed with a --no- prefix</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="spelledOption"/> is <see langword="null"/>.</exception>
    public static CommandLineRefusal CannotBeReversed(string spelledOption) =>
        Create(spelledOption, "the given option cannot be reversed with a --no- prefix");

    /// <summary>
    /// Refuses an option this build knows but cannot honour, as curl refuses an option its libcurl
    /// was built without (ADR-0137),
    /// whether or not <c>-s</c> came first.
    /// </summary>
    /// <param name="spelledOption">The whole argument as typed, such as <c>--ssl-sessions</c>.</param>
    /// <returns>A refusal reading <c>the installed libcurl version does not support this</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="spelledOption"/> is <see langword="null"/>.</exception>
    public static CommandLineRefusal InstalledLibcurlDoesNotSupport(string spelledOption) =>
        Create(spelledOption, "the installed libcurl version does not support this");

    /// <summary>Refuses an option that takes a value but is the last argument.</summary>
    /// <param name="spelledOption">The whole argument as typed.</param>
    /// <returns>A refusal reading <c>requires parameter</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="spelledOption"/> is <see langword="null"/>.</exception>
    public static CommandLineRefusal RequiresParameter(string spelledOption) =>
        Create(spelledOption, "requires parameter");

    /// <summary>Refuses an empty value, or an empty positional argument, where content is expected.</summary>
    /// <param name="spelledOption">The whole argument as typed; empty for a positional argument.</param>
    /// <returns>A refusal reading <c>blank argument where content is expected</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="spelledOption"/> is <see langword="null"/>.</exception>
    public static CommandLineRefusal BlankArgument(string spelledOption) =>
        Create(spelledOption, "blank argument where content is expected");

    /// <summary>
    /// Refuses a <c>--url @file</c> whose file cannot be opened. curl 8.21.0's <c>parse_url</c> prints no
    /// <c>Failed to open</c> line before it, unlike <see cref="DataFileUnreadable"/>.
    /// </summary>
    /// <param name="spelledOption">The whole argument as typed, such as <c>--url</c>.</param>
    /// <returns>A refusal reading <c>error encountered when reading a file</c>, exit 26.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="spelledOption"/> is <see langword="null"/>.</exception>
    public static CommandLineRefusal UrlFileUnreadable(string spelledOption)
    {
        ArgumentNullException.ThrowIfNull(spelledOption);

        return new CommandLineRefusal(CurlExitCode.ReadError, [], spelledOption, ReadErrorReason);
    }

    /// <summary>
    /// Refuses an <c>@-</c> value (<c>-d @-</c>, <c>--data-binary @-</c>, <c>--json @-</c>,
    /// <c>--data-urlencode</c>, <c>--url-query</c>, <c>--variable</c>, <c>-w</c>) when the process was started with
    /// standard input closed (<see cref="ClosedStandardInputStream"/>): curl 8.22.0's <c>fread</c> fails there
    /// and it stops with exit 26 and no <c>Failed to open</c> line (CGR-110, ADR-0949).
    /// </summary>
    /// <param name="spelledOption">The whole argument as typed, such as <c>-d</c>.</param>
    /// <returns>A refusal reading <c>error encountered when reading a file</c>, exit 26.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="spelledOption"/> is <see langword="null"/>.</exception>
    public static CommandLineRefusal StandardInputUnreadable(string spelledOption) => UrlFileUnreadable(spelledOption);

    /// <summary>Refuses a numeric option value that is not a well-formed number.</summary>
    /// <param name="spelledOption">The whole argument as typed.</param>
    /// <returns>A refusal reading <c>expected a proper numerical parameter</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="spelledOption"/> is <see langword="null"/>.</exception>
    public static CommandLineRefusal ExpectedProperNumericalParameter(string spelledOption) =>
        Create(spelledOption, "expected a proper numerical parameter");

    /// <summary>Refuses a numeric option value that is negative.</summary>
    /// <param name="spelledOption">The whole argument as typed.</param>
    /// <returns>A refusal reading <c>expected a positive numerical parameter</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="spelledOption"/> is <see langword="null"/>.</exception>
    public static CommandLineRefusal ExpectedPositiveNumericalParameter(string spelledOption) =>
        Create(spelledOption, "expected a positive numerical parameter");

    /// <summary>Refuses a numeric option value that is larger than the option allows.</summary>
    /// <param name="spelledOption">The whole argument as typed.</param>
    /// <returns>A refusal reading <c>too large number</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="spelledOption"/> is <see langword="null"/>.</exception>
    public static CommandLineRefusal TooLargeNumber(string spelledOption) =>
        Create(spelledOption, "too large number");

    /// <summary>Refuses an extension option that only works on the command line (an argument expander's) when a config file line names it.</summary>
    /// <param name="spelledOption">The option as written in the file.</param>
    /// <returns>A refusal reading <c>cannot be used in a config file</c>, exit code 2.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="spelledOption"/> is <see langword="null"/>.</exception>
    public static CommandLineRefusal CommandLineOnlyOption(string spelledOption) =>
        Create(spelledOption, CommandLineOnlyReason);

    /// <summary>Refuses an option value curl reads but cannot use, such as a size in an unknown unit.</summary>
    /// <param name="spelledOption">The whole argument as typed.</param>
    /// <returns>A refusal reading <c>is badly used here</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="spelledOption"/> is <see langword="null"/>.</exception>
    public static CommandLineRefusal BadlyUsedHere(string spelledOption) =>
        Create(spelledOption, "is badly used here");

    /// <summary>
    /// Refuses a <c>--proto-default</c> scheme curl does not know, with exit code
    /// <see cref="CurlExitCode.UnsupportedProtocol"/> (1), whether or not <c>-s</c> came first
    /// (measured with <c>curl --proto-default bogus</c>, curl 8.21.0, Windows, 2026-09-28).
    /// </summary>
    /// <param name="spelledOption">The whole argument as typed, such as <c>--proto-default</c>.</param>
    /// <returns>A refusal reading <c>a specified protocol is unsupported by libcurl</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="spelledOption"/> is <see langword="null"/>.</exception>
    public static CommandLineRefusal UnsupportedProtocol(string spelledOption)
    {
        ArgumentNullException.ThrowIfNull(spelledOption);

        return new CommandLineRefusal(CurlExitCode.UnsupportedProtocol, [], spelledOption, "a specified protocol is unsupported by libcurl");
    }

    /// <summary>
    /// Refuses <c>-C</c>/<c>--continue-at</c> and <c>-r</c>/<c>--range</c> on one command line,
    /// naming whichever came second: <c>curl: --continue-at is mutually exclusive with --range</c>,
    /// <c>curl: option &lt;spelled&gt;: is badly used here</c> and the try-help line.
    /// </summary>
    /// <remarks>
    /// curl 8.21.0 prints the first line as an error message, which <c>-s</c>/<c>--silent</c>
    /// hides unless <c>-S</c>/<c>--show-error</c> is also given, and only the options read before
    /// the refused one count: <c>-s -r 0-4 -C 5</c> prints two lines, <c>-r 0-4 -C 5 -s</c> and
    /// <c>-s -S -r 0-4 -C 5</c> print three. The other two lines are always printed.
    /// </remarks>
    /// <param name="spelledOption">The whole argument as typed, for whichever option came second.</param>
    /// <param name="errorsHidden">
    /// <see langword="true"/> when <c>-s</c> without <c>-S</c> was read before the refused option.
    /// </param>
    /// <returns>A refusal of three lines, or two when <paramref name="errorsHidden"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="spelledOption"/> is <see langword="null"/>.</exception>
    public static CommandLineRefusal ContinueAtExclusiveWithRange(string spelledOption, bool errorsHidden) =>
        ContinueAtExclusiveWith("--range", spelledOption, errorsHidden);

    /// <summary>
    /// Refuses <c>-C</c>/<c>--continue-at</c> and <c>--remove-on-error</c> on one command line,
    /// naming whichever came second: <c>curl: --continue-at is mutually exclusive with --remove-on-error</c>,
    /// <c>curl: option &lt;spelled&gt;: is badly used here</c> and the try-help line.
    /// </summary>
    /// <remarks>
    /// Measured with the local curl 8.21.0 on 2026-09-28 (BL-494 Notes): <c>-C -</c> and <c>-C 0</c>
    /// count as much as <c>-C 5</c>, a <c>--no-remove-on-error</c> after <c>--remove-on-error</c>
    /// clears it, and the first line is hidden by <c>-s</c> without <c>-S</c> as
    /// <see cref="ContinueAtExclusiveWithRange"/>'s is.
    /// </remarks>
    /// <param name="spelledOption">The whole argument as typed, for whichever option came second.</param>
    /// <param name="errorsHidden">
    /// <see langword="true"/> when <c>-s</c> without <c>-S</c> was read before the refused option.
    /// </param>
    /// <returns>A refusal of three lines, or two when <paramref name="errorsHidden"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="spelledOption"/> is <see langword="null"/>.</exception>
    public static CommandLineRefusal ContinueAtExclusiveWithRemoveOnError(string spelledOption, bool errorsHidden) =>
        ContinueAtExclusiveWith("--remove-on-error", spelledOption, errorsHidden);

    /// <summary>
    /// Refuses <c>-C</c>/<c>--continue-at</c> and <c>--no-clobber</c> on one command line,
    /// naming whichever came second: <c>curl: --continue-at is mutually exclusive with --no-clobber</c>,
    /// <c>curl: option &lt;spelled&gt;: is badly used here</c> and the try-help line.
    /// </summary>
    /// <remarks>
    /// Measured with the local curl 8.21.0 on 2026-10-02 (BL-1223 Notes): <c>-C -</c> counts as much
    /// as <c>-C 5</c>, a <c>--clobber</c> after <c>--no-clobber</c> clears it, and the first line is
    /// hidden by <c>-s</c> without <c>-S</c> as <see cref="ContinueAtExclusiveWithRange"/>'s is.
    /// </remarks>
    /// <param name="spelledOption">The whole argument as typed, for whichever option came second.</param>
    /// <param name="errorsHidden">
    /// <see langword="true"/> when <c>-s</c> without <c>-S</c> was read before the refused option.
    /// </param>
    /// <returns>A refusal of three lines, or two when <paramref name="errorsHidden"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="spelledOption"/> is <see langword="null"/>.</exception>
    public static CommandLineRefusal ContinueAtExclusiveWithNoClobber(string spelledOption, bool errorsHidden) =>
        ContinueAtExclusiveWith("--no-clobber", spelledOption, errorsHidden);

    /// <summary>
    /// Refuses <c>-C</c>/<c>--continue-at</c> beside <paramref name="otherOption"/>, as
    /// <see cref="ContinueAtExclusiveWithRange"/> describes.
    /// </summary>
    /// <param name="otherOption">The long option <c>-C</c> cannot be combined with, dashes included.</param>
    /// <param name="spelledOption">The whole argument as typed, for whichever option came second.</param>
    /// <param name="errorsHidden"><see langword="true"/> when <c>-s</c> without <c>-S</c> was read before the refused option.</param>
    /// <returns>A refusal of three lines, or two when <paramref name="errorsHidden"/>.</returns>
    private static CommandLineRefusal ContinueAtExclusiveWith(string otherOption, string spelledOption, bool errorsHidden)
    {
        ArgumentNullException.ThrowIfNull(spelledOption);

        return new CommandLineRefusal(
            CurlExitCode.FailedInit,
            errorsHidden ? [] : ["curl: --continue-at is mutually exclusive with " + otherOption],
            spelledOption,
            "is badly used here");
    }

    /// <summary>
    /// Refuses an empty command line with <see cref="TryHelpLine"/> alone.
    /// </summary>
    /// <remarks>
    /// Measured with the local curl 8.22.0 (Schannel) on 2026-10-22: <c>curl</c> with no arguments prints only
    /// the try-help line on standard error, no <c>no URL specified</c> line, and exits 2. ADR-0762's
    /// <c>--ai-help</c> variant of that line is superseded; <c>--ai-help</c> is named only in <c>curl --help</c>.
    /// </remarks>
    /// <returns>A refusal of one line, <see cref="TryHelpLine"/>.</returns>
    public static CommandLineRefusal EmptyCommandLine() =>
        new(TryHelpLine);

    /// <summary>
    /// Refuses a command line that, once read, asks for a multipart form post (<c>-F</c> /
    /// <c>--form</c>) and a <c>-d</c> / <c>--data</c> body both. curl 8.21.0 prints only
    /// <see cref="CommandLineWarning.OnlyOneRequestMethod"/> for it, at transfer setup
    /// (<see cref="FoundAtTransferSetup"/>), so those lines are the refusal's, with no
    /// <see cref="TryHelpLine"/>; it exits 2.
    /// </summary>
    /// <remarks>
    /// Measured with the local curl 8.21.0 on 2026-09-26: <c>curl -F a=b -d x http://127.0.0.1:1/</c>
    /// and <c>curl -d x -F a=b http://127.0.0.1:1/</c> print the two warning lines and exit 2 without
    /// connecting; with <c>-s</c> anywhere they print nothing; with no URL, <c>no URL specified</c> is
    /// reported instead.
    /// </remarks>
    /// <param name="warningLines">
    /// The warning's lines, <see cref="CommandLineWarning.OnlyOneRequestMethod"/>; empty when <c>-s</c> hides them.
    /// </param>
    /// <returns>A refusal whose lines are <paramref name="warningLines"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="warningLines"/> is <see langword="null"/>.</exception>
    public static CommandLineRefusal FormAndDataBoth(IReadOnlyList<string> warningLines)
    {
        ArgumentNullException.ThrowIfNull(warningLines);

        return new(CurlExitCode.FailedInit, [], warningLines, foundAtTransferSetup: true);
    }

    /// <summary>
    /// Refuses a byte offset from <c>-C</c>/<c>--continue-at</c> beside a request body, found at transfer
    /// setup (<see cref="FoundAtTransferSetup"/>): <c>curl: (43) HTTP upload cannot be resumed</c>, with no
    /// <see cref="TryHelpLine"/>; it exits 43.
    /// </summary>
    /// <remarks>
    /// Upstream test426 (curl 8.23.0, ADR-1531): <c>-d foobar -C 3</c> exits 43 with that message; curl 8.22.0 said
    /// <c>cannot mix --continue-at with --data</c> and exited 2. <c>-s</c> without <c>-S</c> hides the line;
    /// <c>-C 0</c>, <c>-C -</c> and <c>-G</c> are accepted.
    /// </remarks>
    /// <param name="errorsHidden"><see langword="true"/> when <c>-s</c> without <c>-S</c> was read.</param>
    /// <returns>A refusal of one line, or none when <paramref name="errorsHidden"/>.</returns>
    public static CommandLineRefusal ContinueAtWithBody(bool errorsHidden)
    {
        IReadOnlyList<string> lines = errorsHidden ? [] : ["curl: (43) HTTP upload cannot be resumed"];
        return new(CurlExitCode.BadFunctionArgument, [], lines, foundAtTransferSetup: true);
    }

    /// <summary>
    /// Refuses <c>-C -</c> beside <c>-J</c>/<c>--remote-header-name</c> in one option group, as curl 8.22.0 (Schannel) does,
    /// measured 2026-11-12 (BL-5027): both lines are written even under <c>-s</c>, and a numeric <c>-C 10</c> is not refused.
    /// </summary>
    /// <returns>A refusal of two lines, exit 2.</returns>
    public static CommandLineRefusal ContinueAtWithRemoteHeaderName() =>
        new(CurlExitCode.FailedInit, [], ["curl: --continue-at and --remote-header-name cannot be combined", TryHelpLine], foundAtTransferSetup: true);

    /// <summary>Refuses a command line that has arguments but names no URL.</summary>
    /// <returns>A refusal whose first line is <c>curl: (2) no URL specified</c>, <see cref="FoundAtTransferSetup"/>.</returns>
    public static CommandLineRefusal NoUrlSpecified() =>
        new(CurlExitCode.FailedInit, [NoUrlSpecifiedLine], [NoUrlSpecifiedLine, TryHelpLine], foundAtTransferSetup: true);

    /// <summary>
    /// Refuses an option whose file does not exist, in curl's three lines:
    /// <c>curl: The file '&lt;file&gt;' provided to &lt;long option&gt; does not exist</c>,
    /// <c>curl: option &lt;spelled&gt;: is badly used here</c> and the try-help line.
    /// </summary>
    /// <param name="spelledOption">The whole argument as typed, such as <c>--cacert</c> or <c>--cacert=</c>.</param>
    /// <param name="longOption">The option's long name with its <c>--</c>, as curl names it in the first line.</param>
    /// <param name="file">The value given, possibly empty.</param>
    /// <param name="errorsHidden">
    /// <see langword="true"/> when <c>-s</c> without <c>-S</c> was read before the refused option, which hides
    /// the first line (measured with <c>-s --cacert nope</c> and <c>-s --knownhosts nope</c>, curl 8.21.0,
    /// 2026-09-28).
    /// </param>
    /// <param name="terminalColumns">
    /// The width the first line wraps at, as curl 8.22.0's <c>errorf</c> wraps it (<see cref="WrappedMessage"/>;
    /// measured on Windows on 2026-10-22, BL-3169), or <see langword="null"/> for
    /// <see cref="WrappedMessage.TerminalColumns"/> of this process's <c>COLUMNS</c>.
    /// </param>
    /// <returns>A refusal of three lines or more, or two when <paramref name="errorsHidden"/>.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static CommandLineRefusal FileDoesNotExist(string spelledOption, string longOption, string file, bool errorsHidden, int? terminalColumns = null)
    {
        ArgumentNullException.ThrowIfNull(spelledOption);
        ArgumentNullException.ThrowIfNull(longOption);
        ArgumentNullException.ThrowIfNull(file);

        return new CommandLineRefusal(
            CurlExitCode.FailedInit,
            WrappedErrorLines(errorsHidden, $"The file '{file}' provided to {longOption} does not exist", terminalColumns),
            spelledOption,
            "is badly used here");
    }

    /// <summary>
    /// Refuses a <c>-d @file</c> / <c>--data @file</c> or <c>-H @file</c> / <c>--header @file</c>
    /// whose file cannot be opened or read, in curl's
    /// three lines: <c>curl: Failed to open &lt;file&gt;</c>,
    /// <c>curl: option &lt;spelled&gt;: error encountered when reading a file</c> and the try-help
    /// line, with exit code <see cref="CurlExitCode.ReadError"/> (26).
    /// </summary>
    /// <remarks>
    /// Measured with the local curl 8.21.0 on 2026-09-26: <c>-s</c> without <c>-S</c>, read before
    /// the <c>-d</c>, hides the first line; <c>-d @</c> names the empty file and prints
    /// <c>curl: Failed to open </c> with its trailing space.
    /// </remarks>
    /// <param name="spelledOption">The whole argument as typed, such as <c>-d</c>, <c>-d@missing</c> or <c>--data=@missing</c>.</param>
    /// <param name="file">The file name after <c>@</c>, possibly empty.</param>
    /// <param name="errorsHidden"><see langword="true"/> when <c>-s</c> without <c>-S</c> was read before the refused option.</param>
    /// <param name="terminalColumns">
    /// The width the first line wraps at, as curl 8.22.0's <c>errorf</c> wraps it (<see cref="WrappedMessage"/>;
    /// measured on Windows on 2026-10-22, BL-3169), or <see langword="null"/> for
    /// <see cref="WrappedMessage.TerminalColumns"/> of this process's <c>COLUMNS</c>.
    /// </param>
    /// <returns>A refusal of three lines or more, or two when <paramref name="errorsHidden"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="spelledOption"/> or <paramref name="file"/> is <see langword="null"/>.</exception>
    public static CommandLineRefusal DataFileUnreadable(string spelledOption, string file, bool errorsHidden, int? terminalColumns = null)
    {
        ArgumentNullException.ThrowIfNull(spelledOption);
        ArgumentNullException.ThrowIfNull(file);

        return new CommandLineRefusal(
            CurlExitCode.ReadError,
            WrappedErrorLines(errorsHidden, $"Failed to open {file}", terminalColumns),
            spelledOption,
            ReadErrorReason);
    }

    /// <summary>
    /// Refuses a <c>-d @file</c> / <c>--data @file</c> or <c>-w @file</c> whose file opens but cannot be
    /// read, such as a directory on Linux and macOS, in curl's two lines:
    /// <c>curl: option &lt;spelled&gt;: error encountered when reading a file</c> and the try-help line,
    /// with exit code <see cref="CurlExitCode.ReadError"/> (26). curl prints its <c>Failed to open</c> line
    /// only when <c>fopen</c> fails, so unlike <see cref="DataFileUnreadable"/> there is none (CGR-069).
    /// </summary>
    /// <remarks>Measured with curl 8.18.0 on Linux on 2026-10-28: <c>curl -sS -d @sub URL</c>, <c>sub</c> a directory.</remarks>
    /// <param name="spelledOption">The whole argument as typed, such as <c>-d</c> or <c>--data=@sub</c>.</param>
    /// <returns>A refusal of two lines, exit 26.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="spelledOption"/> is <see langword="null"/>.</exception>
    public static CommandLineRefusal DataFileOpenedButUnreadable(string spelledOption)
    {
        ArgumentNullException.ThrowIfNull(spelledOption);

        return new CommandLineRefusal(CurlExitCode.ReadError, [], spelledOption, ReadErrorReason);
    }

    /// <summary>
    /// Refuses a <c>--data-urlencode</c> value whose content is longer than 2147483647 bytes, in curl 8.24.0's
    /// three lines: <c>curl: too much data to URL encode</c> (hidden when <paramref name="errorsHidden"/>),
    /// <c>curl: option &lt;spelled&gt;: is badly used here</c> and the try-help line, with exit code
    /// <see cref="CurlExitCode.FailedInit"/> (2), because <c>curl_easy_escape</c> takes an <see langword="int"/> length (BL-6795).
    /// </summary>
    /// <remarks>Measured with curl 8.24.0 (Git for Windows ucrt64) on 2026-12-16 with a 2147483649-byte file, <c>x@file</c> and <c>@file</c> alike.</remarks>
    /// <param name="spelledOption">The whole argument as typed, such as <c>--data-urlencode</c>.</param>
    /// <param name="errorsHidden"><see langword="true"/> when <c>-s</c> without <c>-S</c> was read before the refused option.</param>
    /// <returns>A refusal of three lines, or two when <paramref name="errorsHidden"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="spelledOption"/> is <see langword="null"/>.</exception>
    public static CommandLineRefusal TooMuchDataToUrlEncode(string spelledOption, bool errorsHidden)
    {
        ArgumentNullException.ThrowIfNull(spelledOption);

        return new CommandLineRefusal(CurlExitCode.FailedInit, errorsHidden ? [] : ["curl: too much data to URL encode"], spelledOption, "is badly used here");
    }

    /// <summary>
    /// Refuses a <c>-K</c> / <c>--config</c> file that cannot be opened or read, in curl's three lines:
    /// <c>curl: cannot read config from '&lt;file&gt;'</c> (wrapped at <paramref name="terminalColumns"/> as curl wraps it,
    /// and hidden when <paramref name="errorsHidden"/>),
    /// <c>curl: option &lt;spelled&gt;: error encountered when reading a file</c> and the try-help line,
    /// with exit code <see cref="CurlExitCode.ReadError"/> (26).
    /// </summary>
    /// <remarks>
    /// Measured with the local curl 8.21.0 on 2026-09-26: <c>-K nx.cfg</c>, <c>-K ''</c> and
    /// <c>--config=</c> (which names the empty file) each exit 26 with these lines; <c>-s -K nx.cfg</c>
    /// drops the first, <c>-s -S -K nx.cfg</c> keeps it.
    /// </remarks>
    /// <param name="spelledOption">The whole argument as typed, such as <c>-K</c> or <c>--config=</c>, or the option as written in an enclosing file.</param>
    /// <param name="file">The file name as given, possibly empty.</param>
    /// <param name="errorsHidden"><see langword="true"/> when <c>-s</c> without <c>-S</c> was read before the refused option.</param>
    /// <param name="terminalColumns">The width the first line wraps at: <see cref="WrappedMessage.TerminalColumns"/> of the parse's <c>COLUMNS</c> (BL-1973).</param>
    /// <returns>A refusal of three lines or more, or two when <paramref name="errorsHidden"/>.</returns>
    internal static CommandLineRefusal ConfigFileUnreadable(string spelledOption, string file, bool errorsHidden, int terminalColumns) =>
        new(
            CurlExitCode.ReadError,
            ConfigFileUnreadableLines(file, errorsHidden, terminalColumns),
            spelledOption,
            ReadErrorReason);

    /// <summary>
    /// The lines <c>curl: cannot read config from '&lt;file&gt;'</c>, wrapped at <paramref name="terminalColumns"/>
    /// as curl wraps them, or none when <paramref name="errorsHidden"/>. curl 8.21.0 prints them alone, and
    /// goes on with the command line, when the default config file has a line too long to read
    /// (<see cref="ConfigFileSyntax.UnreadableLineLength"/>, GF-0069).
    /// </summary>
    /// <param name="file">The file name as given.</param>
    /// <param name="errorsHidden"><see langword="true"/> when <c>-s</c> without <c>-S</c> is in effect.</param>
    /// <param name="terminalColumns">The width the message wraps at: <see cref="WrappedMessage.TerminalColumns"/> of the parse's <c>COLUMNS</c>.</param>
    /// <returns>The lines, without terminators.</returns>
    internal static IReadOnlyList<string> ConfigFileUnreadableLines(string file, bool errorsHidden, int terminalColumns) =>
        errorsHidden ? [] : WrappedMessage.Lines("curl: ", CannotReadConfigMessage(file), terminalColumns);

    /// <summary>
    /// Refuses a <c>-K</c> / <c>--config</c> read while <see cref="MaximumConfigFileDepth"/> files are
    /// already open: <c>curl: Max config file recursion level reached (5)</c> (hidden when
    /// <paramref name="errorsHidden"/>), <c>curl: option &lt;spelled&gt;: is badly used here</c> and the
    /// try-help line. Each enclosing file then adds its own line (see <see cref="ConfigFileOptionRefused"/>).
    /// </summary>
    /// <param name="spelledOption">The option as written in the file.</param>
    /// <param name="errorsHidden"><see langword="true"/> when <c>-s</c> without <c>-S</c> is in effect.</param>
    /// <returns>The refusal.</returns>
    internal static CommandLineRefusal ConfigFileTooDeep(string spelledOption, bool errorsHidden) =>
        new(
            CurlExitCode.FailedInit,
            ErrorMessageLines(errorsHidden, $"Max config file recursion level reached ({MaximumConfigFileDepth})"),
            spelledOption,
            "is badly used here");

    /// <summary>
    /// Refuses a <c>-:</c> / <c>--next</c> on the command line whose option group has no URL yet:
    /// <c>curl: missing URL before --next</c> (hidden when <paramref name="errorsHidden"/>),
    /// <c>curl: option &lt;spelled&gt;: is badly used here</c> and the try-help line.
    /// </summary>
    /// <remarks>
    /// Measured with the local curl 8.21.0 on 2026-09-28 (BL-508 Notes): <c>curl --next URL</c>,
    /// <c>curl URL --next --next URL</c> and <c>curl -: URL</c> (spelled <c>-:</c>) print all three
    /// lines and exit 2 before any transfer; <c>curl -s --next URL</c> and <c>curl -s: URL</c> (spelled
    /// <c>-s:</c>) print the last two; <c>-sS</c> prints all three.
    /// </remarks>
    /// <param name="spelledOption">The whole argument as typed.</param>
    /// <param name="errorsHidden"><see langword="true"/> when <c>-s</c> without <c>-S</c> is in effect.</param>
    /// <returns>The refusal.</returns>
    internal static CommandLineRefusal MissingUrlBeforeNext(string spelledOption, bool errorsHidden) =>
        new(
            CurlExitCode.FailedInit,
            ErrorMessageLines(errorsHidden, "missing URL before --next"),
            spelledOption,
            "is badly used here");

    /// <summary>
    /// Refuses a second URL in an option group with an <c>--etag-save</c> or <c>--etag-compare</c>, or such an
    /// option read after a second URL: <c>curl: The etag options only work on a single URL</c> (hidden when
    /// <paramref name="errorsHidden"/>), <c>curl: option &lt;spelled&gt;: is badly used here</c> and the
    /// try-help line.
    /// </summary>
    /// <remarks>
    /// Measured with the local curl 8.21.0 on 2026-09-29 (BL-619 Notes): <c>--etag-save f URL URL</c> names the
    /// second URL, <c>URL URL --etag-save f</c> names <c>--etag-save</c>, and <c>--etag-save f --url URL --url URL</c>
    /// names <c>--url</c>; each exits 2 before any transfer.
    /// </remarks>
    /// <param name="spelledOption">The whole argument as typed.</param>
    /// <param name="errorsHidden"><see langword="true"/> when <c>-s</c> without <c>-S</c> is in effect.</param>
    /// <returns>The refusal.</returns>
    internal static CommandLineRefusal EtagOptionsWithSeveralUrls(string spelledOption, bool errorsHidden) =>
        new(
            CurlExitCode.FailedInit,
            ErrorMessageLines(errorsHidden, "The etag options only work on a single URL"),
            spelledOption,
            "is badly used here");

    /// <summary>
    /// Refuses a minimum TLS version option (<c>--tlsv1.1</c>, <c>--tlsv1.2</c>, <c>--tlsv1.3</c>) read after a
    /// <c>--tls-max</c> below it: <c>curl: Minimum TLS version set higher than max</c> (hidden when
    /// <paramref name="errorsHidden"/>), <c>curl: option &lt;spelled&gt;: is badly used here</c> and the
    /// try-help line.
    /// </summary>
    /// <remarks>
    /// Measured with the local curl 8.21.0 (Schannel) on 2026-09-28 (BL-502 Notes): <c>--tls-max 1.2 --tlsv1.3</c>,
    /// <c>--tls-max 1.1 --tlsv1.2</c> and <c>--tls-max 1.0 --tlsv1.1</c> exit 2 with these lines; <c>-s</c> drops the
    /// first and <c>-sS</c> keeps it.
    /// </remarks>
    /// <param name="spelledOption">The whole argument as typed.</param>
    /// <param name="errorsHidden"><see langword="true"/> when <c>-s</c> without <c>-S</c> is in effect.</param>
    /// <returns>The refusal.</returns>
    internal static CommandLineRefusal MinimumTlsVersionAboveMaximum(string spelledOption, bool errorsHidden) =>
        new(
            CurlExitCode.FailedInit,
            ErrorMessageLines(errorsHidden, "Minimum TLS version set higher than max"),
            spelledOption,
            "is badly used here");

    /// <summary>
    /// Refuses a <c>--proto</c> or <c>--proto-redir</c> value naming a scheme curl does not know:
    /// <c>curl: unrecognized protocol '&lt;name&gt;'</c> (hidden when <paramref name="errorsHidden"/>),
    /// <c>curl: option &lt;spelled&gt;: is badly used here</c> and the try-help line.
    /// </summary>
    /// <remarks>
    /// Measured with the Windows curl 8.22.0 on 2026-10-13 (BL-2143, AF-0184): <c>--proto x</c>,
    /// <c>--proto http,bogus</c> and <c>--proto-redir x</c> exit 2 with these lines and send nothing; <c>-s</c>
    /// drops the first and <c>-sS</c> keeps it. curl 8.21.0 only warned and went on.
    /// </remarks>
    /// <param name="spelledOption">The whole argument as typed.</param>
    /// <param name="name">The name as curl repeats it: without its modifier, cut to its first 31 characters.</param>
    /// <param name="errorsHidden"><see langword="true"/> when <c>-s</c> without <c>-S</c> is in effect.</param>
    /// <returns>The refusal.</returns>
    internal static CommandLineRefusal UnrecognizedProtocol(string spelledOption, string name, bool errorsHidden) =>
        new(
            CurlExitCode.FailedInit,
            ErrorMessageLines(errorsHidden, $"unrecognized protocol '{name}'"),
            spelledOption,
            "is badly used here");

    /// <summary>
    /// Refuses a <c>--tls-max</c> read after a minimum TLS version above it: <c>curl: --tls-max set lower than minimum accepted version</c> (hidden when
    /// <paramref name="errorsHidden"/>), <c>curl: option &lt;spelled&gt;: is badly used here</c> and the
    /// try-help line.
    /// </summary>
    /// <remarks>
    /// Measured with the local curl 8.21.0 (Schannel) on 2026-09-28 and curl 8.18.0 (OpenSSL) the same day
    /// (BL-502 Notes): <c>--tlsv1.3 --tls-max 1.2</c>, <c>--tlsv1.1 --tls-max 1.0</c>
    /// exit 2 with these lines (curl 8.21.0 also refused <c>--tls-max default</c> after a minimum; curl 8.24.0 accepts it, BL-6844); <c>-s</c> drops the
    /// first and <c>-sS</c> keeps it.
    /// </remarks>
    /// <param name="spelledOption">The whole argument as typed.</param>
    /// <param name="errorsHidden"><see langword="true"/> when <c>-s</c> without <c>-S</c> is in effect.</param>
    /// <returns>The refusal.</returns>
    internal static CommandLineRefusal MaximumTlsVersionBelowMinimum(string spelledOption, bool errorsHidden) =>
        new(
            CurlExitCode.FailedInit,
            ErrorMessageLines(errorsHidden, "--tls-max set lower than minimum accepted version"),
            spelledOption,
            "is badly used here");

    /// <summary>
    /// Refuses a <c>--rate</c> period whose unit curl does not know or whose length does not fit a
    /// <see cref="long"/>: <c>curl: unsupported --rate unit</c> for the first, <c>curl: too large --rate unit</c>
    /// for the second (both hidden when <paramref name="errorsHidden"/>), then
    /// <c>curl: option &lt;spelled&gt;: too large number</c> when the length does not fit and
    /// <c>is badly used here</c> otherwise, and the try-help line.
    /// </summary>
    /// <remarks>
    /// Measured with the local curl 8.21.0 (Schannel) on 2026-09-29 (BL-650 Notes): <c>1/x</c> is badly used,
    /// <c>1/9223372036854776s</c> too large, and <c>1/2562047788016x</c> prints both messages and is too large;
    /// <c>-s</c> drops the messages and <c>-sS</c> keeps them.
    /// </remarks>
    /// <param name="spelledOption">The whole argument as typed.</param>
    /// <param name="errorsHidden"><see langword="true"/> when <c>-s</c> without <c>-S</c> is in effect.</param>
    /// <param name="unitUnsupported"><see langword="true"/> when the unit letter is not <c>s</c>, <c>m</c>, <c>h</c> or <c>d</c>.</param>
    /// <param name="unitTooLarge"><see langword="true"/> when the period's length does not fit a <see cref="long"/>.</param>
    /// <returns>The refusal.</returns>
    internal static CommandLineRefusal RequestRateUnitRefused(string spelledOption, bool errorsHidden, bool unitUnsupported, bool unitTooLarge)
    {
        string[] messages = errorsHidden
            ? []
            : [.. unitUnsupported ? ["curl: unsupported --rate unit"] : Array.Empty<string>(), .. unitTooLarge ? ["curl: too large --rate unit"] : Array.Empty<string>()];

        return new(CurlExitCode.FailedInit, messages, spelledOption, unitTooLarge ? "too large number" : "is badly used here");
    }

    /// <summary>
    /// Refuses a line of a <c>-K</c> file whose parameter its option did not use (a flag given a
    /// parameter, as in <c>silent foo</c>), with the reason <c>had unsupported trailing garbage</c>.
    /// Only its reason and exit code are ever shown, through <see cref="ConfigFileOptionRefused"/>.
    /// </summary>
    /// <param name="spelledOption">The option as written in the file.</param>
    /// <returns>The refusal.</returns>
    internal static CommandLineRefusal UnusedConfigFileParameter(string spelledOption) =>
        Create(spelledOption, "had unsupported trailing garbage");

    /// <summary>
    /// Refuses the <c>-K</c> / <c>--config</c> option <paramref name="spelledOption"/> because line
    /// <paramref name="lineNumber"/> of its file was refused with <paramref name="lineRefusal"/>, as curl
    /// 8.21.0 reports it: the line refusal's own error lines, then
    /// <c>curl: &lt;file&gt;:&lt;line&gt; config file option '&lt;option&gt;' &lt;reason&gt;</c>, then, when
    /// the line failed to read a file, <c>curl: cannot read config from '&lt;file&gt;'</c>, then
    /// <c>curl: option &lt;spelled&gt;: &lt;reason&gt;</c> and the try-help line. The reason is the line
    /// refusal's, except that an unknown option becomes <c>found an unknown config option</c>; the exit
    /// code is the line refusal's. The two error lines are wrapped at 79 columns as curl wraps them,
    /// and hidden when <paramref name="errorsHidden"/>.
    /// </summary>
    /// <param name="spelledOption">The <c>-K</c> option as typed, or as written in the enclosing file.</param>
    /// <param name="file">The file name as curl shows it: as given, or <c>&lt;stdin&gt;</c> for <c>-</c>.</param>
    /// <param name="lineNumber">The line's number, counting only lines that are neither blank nor comments, as curl counts.</param>
    /// <param name="option">The option as written on the line.</param>
    /// <param name="lineRefusal">Why the line was refused.</param>
    /// <param name="errorsHidden"><see langword="true"/> when <c>-s</c> without <c>-S</c> is in effect after the line.</param>
    /// <returns>The refusal.</returns>
    internal static CommandLineRefusal ConfigFileOptionRefused(string spelledOption, string file, int lineNumber, string option, CommandLineRefusal lineRefusal, bool errorsHidden)
    {
        IReadOnlyList<string> lineErrorLines = ConfigFileLineErrorLines(file, lineNumber, option, lineRefusal, errorsHidden);
        if (lineRefusal.Reason == CommandLineOnlyReason)
        {
            // The file line already says it all; a second line blaming -K would mislead (BL-5344).
            return new(lineRefusal.ExitCode, lineErrorLines, [.. lineErrorLines, TryHelpLine], echoesConfigFileText: true);
        }

        return new(
            lineRefusal.ExitCode,
            lineErrorLines,
            spelledOption,
            lineRefusal.Reason == UnknownOptionReason ? "found an unknown config option" : lineRefusal.Reason,
            echoesConfigFileText: true);
    }

    /// <summary>
    /// The error lines curl 8.21.0 prints when line <paramref name="lineNumber"/> of a config file is
    /// refused: the line refusal's own error lines, then
    /// <c>curl: &lt;file&gt;:&lt;line&gt; config file option '&lt;option&gt;' &lt;reason&gt;</c>, then, when the
    /// line failed to read a file, <c>curl: cannot read config from '&lt;file&gt;'</c>; the two lines of its
    /// own wrapped at 79 columns and hidden when <paramref name="errorsHidden"/>.
    /// </summary>
    /// <param name="file">The file name as curl shows it.</param>
    /// <param name="lineNumber">The line's number, counting only lines that are neither blank nor comments.</param>
    /// <param name="option">The option as written on the line.</param>
    /// <param name="lineRefusal">Why the line was refused.</param>
    /// <param name="errorsHidden"><see langword="true"/> when <c>-s</c> without <c>-S</c> is in effect after the line.</param>
    /// <returns>The lines, without terminators.</returns>
    internal static IReadOnlyList<string> ConfigFileLineErrorLines(string file, int lineNumber, string option, CommandLineRefusal lineRefusal, bool errorsHidden)
    {
        IReadOnlyList<string> readErrorLines = lineRefusal.ExitCode == CurlExitCode.ReadError
            ? ErrorMessageLines(errorsHidden, CannotReadConfigMessage(file))
            : [];
        return
        [
            .. lineRefusal.ErrorLines,
            .. ErrorMessageLines(errorsHidden, $"{file}:{lineNumber} config file option '{option}' {lineRefusal.Reason}"),
            .. readErrorLines,
        ];
    }

    /// <summary>
    /// Refuses an option whose <c>--expand-</c> value could not be expanded, or a <c>--variable</c> that
    /// imports an environment variable that is not set: <paramref name="errorMessage"/> as a <c>curl: </c>
    /// error line (hidden when <paramref name="errorsHidden"/>), then
    /// <c>curl: option &lt;spelled&gt;: variable expansion failure</c> and the try-help line.
    /// </summary>
    /// <remarks>
    /// Measured with the local curl 8.21.0 on 2026-09-27: <c>--expand-data '{{a:bogus}}'</c> prints
    /// <c>curl: unknown variable function in ':bogus'</c> first, <c>--variable %UNSET</c> prints
    /// <c>curl: Variable 'UNSET' import fail, not set</c>, and <c>--expand-silent x</c> prints no error line.
    /// </remarks>
    /// <param name="spelledOption">The whole argument as typed, such as <c>--expand-data</c> or <c>--variable</c>.</param>
    /// <param name="errorMessage">The error message curl prints first, without its <c>curl: </c>; <see langword="null"/> when there is none.</param>
    /// <param name="errorsHidden"><see langword="true"/> when <c>-s</c> without <c>-S</c> was read before the refused option.</param>
    /// <returns>The refusal, exit code <see cref="CurlExitCode.FailedInit"/>.</returns>
    internal static CommandLineRefusal VariableExpansionFailure(string spelledOption, string? errorMessage, bool errorsHidden) =>
        new(
            CurlExitCode.FailedInit,
            errorMessage is null ? [] : ErrorMessageLines(errorsHidden, errorMessage),
            spelledOption,
            "variable expansion failure");

    /// <summary>
    /// Refuses a <c>--variable</c> whose <c>[start-end]</c> byte range is malformed or runs backwards:
    /// <c>curl: option &lt;spelled&gt;: syntax error in --variable argument</c> and the try-help line.
    /// </summary>
    /// <param name="spelledOption">The whole argument as typed.</param>
    /// <returns>The refusal, exit code <see cref="CurlExitCode.FailedInit"/>.</returns>
    internal static CommandLineRefusal VariableSyntaxError(string spelledOption) =>
        Create(spelledOption, "syntax error in --variable argument");

    /// <summary>
    /// Refuses a <c>--variable name@file</c> whose file cannot be opened:
    /// <c>curl: Failed to open &lt;file&gt;: &lt;reason&gt;</c> (hidden when <paramref name="errorsHidden"/>),
    /// <c>curl: option &lt;spelled&gt;: error encountered when reading a file</c> and the try-help line, with
    /// exit code <see cref="CurlExitCode.ReadError"/> (26).
    /// </summary>
    /// <param name="spelledOption">The whole argument as typed.</param>
    /// <param name="file">The file name after <c>@</c>, possibly empty.</param>
    /// <param name="reason">The C library's reason, such as <c>No such file or directory</c>.</param>
    /// <param name="errorsHidden"><see langword="true"/> when <c>-s</c> without <c>-S</c> was read before the refused option.</param>
    /// <returns>The refusal.</returns>
    internal static CommandLineRefusal VariableFileUnreadable(string spelledOption, string file, string reason, bool errorsHidden) =>
        new(
            CurlExitCode.ReadError,
            ErrorMessageLines(errorsHidden, $"Failed to open {file}: {reason}"),
            spelledOption,
            ReadErrorReason);

    private static string CannotReadConfigMessage(string file) => $"cannot read config from '{file}'";

    /// <summary>An error message's lines as curl prints them, or none when errors are hidden.</summary>
    private static IReadOnlyList<string> ErrorMessageLines(bool errorsHidden, string message) =>
        errorsHidden ? [] : WrappedMessage.Lines("curl: ", message);

    /// <summary>
    /// An error message's lines wrapped at <paramref name="terminalColumns"/>, or at this process's <c>COLUMNS</c>
    /// when it is <see langword="null"/>, or none when errors are hidden.
    /// </summary>
    private static IReadOnlyList<string> WrappedErrorLines(bool errorsHidden, string message, int? terminalColumns) =>
        errorsHidden
            ? []
            : WrappedMessage.Lines("curl: ", message, terminalColumns ?? WrappedMessage.TerminalColumns(Environment.GetEnvironmentVariable("COLUMNS")));

    private static CommandLineRefusal Create(string spelledOption, string reason)
    {
        ArgumentNullException.ThrowIfNull(spelledOption);

        return new CommandLineRefusal(CurlExitCode.FailedInit, [], spelledOption, reason);
    }
}
