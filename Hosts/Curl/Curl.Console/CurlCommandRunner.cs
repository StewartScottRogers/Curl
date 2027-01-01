using System.Collections.Concurrent;
using System.Text;
using Curl.Api.EngineContracts;
using Curl.Authentication;
using Curl.Cli;
using Curl.Core;
using Curl.Core.FileSystem;
using Curl.Core.Hsts;
using Curl.Core.Multipart;
using Curl.Engine;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Arguments;
using Curl.Extension.Composition;
using Curl.Networking;
using Curl.Output;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Runs one command line: parses it with <see cref="CommandLineParser" />, turns each URL
/// into a <see cref="TransferContext" />, performs it through a <see cref="RedirectFollower" />
/// over the <see cref="ProtocolDispatcher" /> built for that command line, and prints curl 8.21.0's
/// <c>curl: (N) &lt;message&gt;</c> line for each failure.
/// </summary>
/// <param name="createTransferDispatch">
/// Builds, from one option group of the accepted command line, the dispatcher that performs each
/// transfer with the handler for its scheme and the warning lines printed before each transfer;
/// called once per <c>-:</c> / <c>--next</c> option group that runs, and not at all for a refused
/// command line. It takes the options because
/// the network handlers' TLS settings, and the warnings for the ones the build ignores,
/// come from them.
/// </param>
/// <param name="fileSystem">
/// Opens the <c>-o</c> / <c>--output</c> files, the <c>-b</c> cookie files and the <c>-c</c> jar.
/// </param>
/// <param name="outputFileTimeSetter">
/// Stamps an <c>-o</c> file with the source's modification time under <c>-R</c> /
/// <c>--remote-time</c>.
/// </param>
/// <param name="standardOutput">
/// The raw standard output stream; a URL with no matching <c>-o</c> writes its bytes here,
/// unencoded.
/// </param>
/// <param name="standardError">
/// The raw standard error stream; each line is written as UTF-8 followed by
/// <see cref="Environment.NewLine" />.
/// </param>
/// <param name="standardInput">
/// The raw standard input stream, given to a <c>telnet</c> transfer as its
/// <see cref="ITransferContext.Upload" />, because curl's telnet "sends what it reads on
/// stdin" (ADR-0006), to a <c>-T -</c> upload, and to the default
/// <see cref="MultipartFormBodyBuilder" /> for <c>-F name=@-</c> and <c>-F name=&lt;-</c> parts
/// (ADR-0062). Every other scheme's upload is <see langword="null" />.
/// </param>
/// <param name="runsOnWindows">
/// Whether the process runs on Windows, where each <c>-o</c> name is rewritten by
/// <see cref="WindowsOutputFileNameSanitizer" /> before it is used, as curl 8.21.0 does.
/// </param>
/// <param name="terminalColumns">
/// The terminal width, from <see cref="TerminalColumns" />, at which each <c>Warning: </c>
/// line is wrapped by <see cref="WarningLineWrapper" /> before it is written; curl's default
/// of 79 when not given.
/// </param>
/// <param name="writesProgressMeter">
/// Whether this runner writes curl's progress meter at all; the composition passes
/// <see langword="true" />. See <see cref="ShowsProgressMeter" /> for when it is shown.
/// </param>
/// <param name="standardOutputIsTerminal">
/// Whether standard output is a terminal, where curl hides the meter of a transfer with no
/// <c>-o</c>.
/// </param>
/// <param name="formBodyBuilder">
/// Builds each transfer's <c>-F</c> / <c>--form-string</c> body; when not given, one reading the
/// real disk, encoding text in the platform's encoding (ADR-0027: the one
/// <see cref="CredentialEncoding.CommandLineText" /> gives) and drawing random boundaries with
/// <see cref="MultipartBoundary.CreateRandom" />.
/// </param>
/// <param name="writeOutFileOpener">
/// Opens the <c>%output{file}</c> targets of a <c>-w</c> template; when not given, a
/// <see cref="RefusingWriteOutFileOpener" />.
/// </param>
/// <param name="timeProvider">
/// The provider that took each transfer's <see cref="TransferTimings" />, which the <c>-w</c>
/// <c>time_*</c> variables are measured with, and the clock <c>%time{format}</c> reads;
/// <see cref="TimeProvider.System" /> when not given.
/// </param>
/// <param name="hstsClock">
/// The clock the run's HSTS cache counts expiries on and a <c>Strict-Transport-Security</c>
/// header's <c>max-age</c> counts from, in place of <paramref name="timeProvider" />: the
/// harness's stand-in for curl's debug build under <c>CURL_TIME</c> (ADR-0493, BL-2234);
/// <see langword="null" />, the default, uses <paramref name="timeProvider" />.
/// </param>
/// <param name="hstsLearnsOverHttp">
/// Whether the run's HSTS cache learns a <c>Strict-Transport-Security</c> header received over plain
/// <c>http</c> too: the harness's stand-in for curl's debug build under <c>CURL_HSTS_HTTP</c>
/// (ADR-0494, BL-2250); off by default, as in curl's release build.
/// </param>
/// <param name="altSvcUsesOverHttp">
/// Whether each <c>--alt-svc</c> cache learns <c>Alt-Svc</c> headers received over plain <c>http</c>
/// and looks up a plain <c>http</c> origin's alternatives too: the harness's stand-in for curl's debug
/// build under <c>CURL_ALTSVC_HTTP</c> (ADR-0497, BL-2263); off by default, as in curl's release build.
/// </param>
/// <param name="transferPerformer">
/// Performs each transfer attempt and numbers the run's transfers and connections (ADR-0506, BL-2282);
/// <see langword="null" /> for one on the runner's clock.
/// </param>
/// <param name="parsesAsQuicBuild">
/// Whether the command line is read as a curl built with a QUIC library reads it (<see cref="CommandLineOptions.ActsAsQuicBuild" />),
/// accepting <c>--http3</c> and <c>--http3-only</c>; off by default, as every reference build refuses them (ADR-0540).
/// Tests and the conformance harness turn it on to reach the hand-built HTTP/3.
/// </param>
/// <param name="curlEngine">
/// The engine whose easy handles perform each serial transfer's attempts (ADR-0506, ADR-0552): one handle per
/// transfer, one <see cref="Api.EngineContracts.IEasyTransfer.PerformAsync" /> per attempt, <c>--retry</c> attempts
/// included; each handle must be an <see cref="IToolEasyTransfer" />. <see langword="null" /> for a
/// <see cref="ManagedCurlEngine" /> on the runner's clock. <c>-Z</c> transfers still perform directly until
/// the engine's multi handle lands (ADR-0506, phase 3).
/// </param>
/// <param name="easySetoptsOf">
/// The <c>curl_easy_setopt</c> calls a transfer's easy options make on its handle; <see langword="null" /> for
/// <see cref="EasySetoptsFromCommandLine.Of" />. Tests pass calls libcurl refuses, which no command line reaches
/// (BL-2491, ADR-0631).
/// </param>
/// <param name="writeOutTimeDialect">
/// The C runtime whose <c>strftime</c> a <c>-w</c> <c>%time{format}</c> follows; the composition
/// passes the platform's (<see cref="CurlComposition.WriteOutTimeDialectFor" />), and
/// <see cref="WriteOutTimeDialect.WindowsCRuntime" /> is used when not given.
/// </param>
/// <param name="outputPaths">
/// Creates the <c>--create-dirs</c> directories and checks for a <c>--skip-existing</c> file; a
/// <see cref="PhysicalOutputPaths" /> when not given.
/// </param>
/// <param name="configFileReader">
/// Reads the default config file (<c>.curlrc</c>), each <c>-K</c> / <c>--config</c> file, and every
/// file an option names, such as a <c>-d @file</c>; <see cref="DiskDataFileReader.ForProcess" /> when
/// not given.
/// </param>
/// <param name="defaultConfigFileSearch">
/// Lists where to look for the default config file, read before the command line unless the first
/// argument starts with <c>-q</c> or is <c>--disable</c>; the composition passes
/// <see cref="DefaultConfigFileSearch.ForProcess" />. When not given, no default config file is read.
/// </param>
/// <param name="readEnvironmentVariable">
/// Returns the value of the named environment variable, or <see langword="null" /> when it is not
/// set; the <see cref="IpfsGatewayRewriter" /> reads <c>IPFS_GATEWAY</c>, <c>IPFS_PATH</c> and
/// <c>HOME</c> through it, and the gateway file through the config-file reader. The composition
/// passes <see cref="Environment.GetEnvironmentVariable(string)" />; when not given, no variable is
/// set, which keeps tests off the real environment.
/// </param>
/// <param name="terminalRendersStyles">
/// Whether the terminal on standard output renders bold, curl's <c>tool_term_has_bold</c>: always off
/// Windows, and on Windows once virtual-terminal processing is on (<see cref="StandardOutputVirtualTerminal" />).
/// With <paramref name="standardOutputIsTerminal" /> and <c>--styled-output</c>, the <c>-i</c> and <c>-I</c>
/// header lines written to standard output are styled (<see cref="HeaderStylesFor" />, ADR-0246); off when not given.
/// </param>
/// <param name="accountHomeDirectory">
/// The account's home directory from the user database, where an <c>scp</c> or <c>sftp</c> transfer looks
/// for <c>.ssh/known_hosts</c> last off Windows (<see cref="SshKnownHostsFileSearch" />); the composition
/// passes .NET's user profile folder. When not given, only the environment is searched.
/// </param>
/// <param name="runConnectionCache">
/// The connection cache every option group's dispatch shares, closed once the run's transfers end
/// (ADR-0285, BL-754); <see langword="null" /> when each group's dispatch keeps its own.
/// </param>
/// <param name="tlsSessions">
/// The run's TLS session cache, which the <c>--ssl-sessions</c> file is loaded into before the
/// transfers and saved from after them (ADR-0319, <see cref="TlsSessionFileLines" />);
/// <see langword="null" /> to leave the file alone.
/// </param>
/// <param name="extendedAttributeWriter">
/// Stores <c>--xattr</c>'s attributes on an <c>-o</c> / <c>-O</c> file after a successful transfer
/// (<see cref="OutputFileExtendedAttributes" />, ADR-0320); <see langword="null" /> where curl
/// writes none, as on Windows, and in tests that give none.
/// </param>
/// <remarks>
/// <para>
/// The command line is parsed after the default config file, so its options apply first and the
/// command line's after them; a <c>-K</c> file's options apply where the <c>-K</c> stands, as in
/// curl 8.21.0 (measured 2026-09-27, BL-243). When a default config file was read and <c>-v</c> or a
/// <c>--trace</c> option is on, the accepted command line's warning lines are followed by curl's
/// <c>Note: Read config file from '&lt;path&gt;'</c>, wrapped as a warning is but with its own
/// prefix, unless <c>-s</c> was given (curl 8.22.0, BL-2173), before a <c>-V</c> version or the first transfer.
/// </para>
/// <para>
/// URLs are transferred in command-line order; a failure does not stop the rest, and the
/// exit code is the last transfer's, as curl's is. The exceptions are <c>--fail-early</c>,
/// under which the first failure stops the run with its own exit code, and a resumed transfer
/// whose <c>-o</c> file cannot be opened: curl stops the run there with exit 23. Under <c>-Z</c>
/// up to <c>--parallel-max</c> transfers run at once and report in completion order, and the exit
/// code is the first failure's (ADR-0127, <see cref="ParallelRun" />). The first <c>-o</c> receives the first
/// URL, the second the second, and so on. A failure's line is printed unless <c>-s</c> was
/// given without <c>-S</c>, and only when the failure carries a message. An <c>-o</c> file
/// that cannot be created prints curl's <c>Warning: Failed to open the file</c> line first,
/// unless <c>-s</c> was given, with or without <c>-S</c>. A transfer whose write to standard
/// output fails while the body still fits curl's 4096-byte stdio buffer exits 23 and prints
/// curl's <c>curl: Failed writing body</c>, with no <c>(23)</c>, under the same <c>-s</c> /
/// <c>-S</c> rule as any failure; a larger body reports the handler's own write failure.
/// </para>
/// <para>
/// Each transfer starts with the <see cref="TransferDispatch.WarningLinesBeforeEachTransfer" />,
/// unless <c>-s</c> was given anywhere on the command line, with or without <c>-S</c>: once per
/// URL, before its malformed-URL, range, <c>-o</c> or transfer lines, but after a <c>-D</c> file
/// that cannot be opened, which ends the run without them. curl 8.21.0 (Schannel) prints its
/// <c>--capath</c> lines this way, measured on 2026-09-26.
/// </para>
/// <para>
/// The parser's warning lines come first on standard error, whether or not the command line
/// is accepted, each <c>--stderr</c> moving the lines after it to its file as curl's does while
/// it parses; a refused command line then prints the refusal's lines and transfers nothing.
/// An accepted command line's warning lines for after the transfers, such as curl's
/// <c>Warning: Got more output options than URLs</c>, come last, after every transfer's
/// lines; they do not change the exit code.
/// </para>
/// <para>
/// Each transfer carries the <c>-r</c> text and its parsed range, the <c>-C</c> offset and the
/// <c>--max-filesize</c> limit. Range text that names no range ends the transfer with exit 33
/// before it is dispatched, except on an <c>http</c> or <c>https</c> URL, where curl sends the
/// text verbatim. <c>-C -</c> resumes from the size of the URL's <c>-o</c> file,
/// and a transfer that resumes past byte zero appends to that file, opening it first.
/// </para>
/// <para>
/// Each transfer's header lines go where <c>-D</c> says: standard output for <c>-D -</c>,
/// otherwise the named file, opened before the transfer. Under <c>-i</c> or <c>-I</c> they
/// also go to the body output (<see cref="TransferContextFactory" />). A <c>-D</c> file that cannot be
/// opened prints curl's <c>curl: Failed to open &lt;file&gt;</c>, under the same <c>-s</c> /
/// <c>-S</c> rule as any failure, and stops the run with exit 23.
/// </para>
/// <para>
/// A successful transfer, or one <c>-f</c> failed with exit 22, is followed on standard error by curl's progress
/// meter (<see cref="ProgressMeterLines.HeaderLines" />, then the status lines
/// <see cref="TransferProgressRecorder" /> drew from the handler's byte reports), preceded by curl's
/// <c>** Resuming transfer from byte position N</c> line when it resumed past byte zero.
/// From the handler's first report that the transfer started, the meter is written as it is
/// drawn, so a terminal sees the status line rewritten in place; what is drawn after the
/// transfer, and all of it for a transfer never reported started, is written when it ends
/// (ADR-0099). Under <c>-#</c> the bar
/// <see cref="ProgressBarRecorder" /> drew is written in the meter's place, with no resuming line,
/// and its newline follows the transfer's failure lines (ADR-0082).
/// </para>
/// <para>
/// Every transfer goes through <see cref="RedirectFollower" /> with the
/// <see cref="RedirectPolicy" /> <see cref="RedirectPolicyMapping" /> maps from the option
/// group, so under <c>-L</c> each redirect is followed into the same body and header outputs:
/// <c>-L -i</c> writes every response's head and the last response's body, and following one
/// redirect more than <c>--max-redirs</c> allows fails with exit 47,
/// <c>Maximum (N) redirects followed</c>, as curl 8.21.0 does. Without <c>-L</c> the
/// follower dispatches once.
/// </para>
/// <para>
/// Under <c>-R</c> a successful transfer to an <c>-o</c> file whose result carries
/// <see cref="TransferResult.SourceLastWriteTimeUtc" /> sets the file's last-write time to it,
/// after the file is closed. As in curl 8.21.0 the time is applied even when the transfer
/// wrote no body, as for an unmet <c>-z</c>. A transfer to standard output has no file to stamp.
/// </para>
/// <para>
/// With <c>-F</c> / <c>--form-string</c> each URL gets its own multipart body, built after the
/// URL and range are checked and before anything is sent, and closed when the transfer ends. A
/// form file that cannot be opened ends that transfer with the builder's exit 26 and no
/// connection, as curl 8.21.0 does.
/// </para>
/// <para>
/// With <c>-w</c> each transfer's template is rendered by <see cref="WriteOutTemplateRenderer" />
/// after its failure lines, whether it succeeded or failed, and also after a <c>-D</c> or resumed
/// <c>-o</c> file that could not be opened, as curl 8.21.0 does (measured 2026-09-26, BL-235).
/// On Windows curl writes standard error, and standard output until a body is sent there, in
/// text mode, so those line feeds are written as CR LF (<see cref="LineFeedToCrLfStream" />).
/// Because curl's standard output is buffered, its mode when the buffer is written out decides:
/// the template's standard output is binary once any transfer of the run sends its body to
/// standard output, including a later one (see <see cref="IsStandardOutputBinaryForWriteOut" />).
/// </para>
/// <para>
/// With <c>-b</c> or <c>-c</c>, the <see cref="TransferDispatch.Cookies" /> load their <c>-b</c>
/// files, <c>-b -</c> from standard input, before the first <c>http</c> or <c>https</c> transfer
/// (<see cref="TransferPerformer.LoadCookieFilesAsync" />), and the <c>-c</c> jar is written after each <c>http</c> or
/// <c>https</c> transfer's <c>-w</c> output (<see cref="TransferPerformer.WriteCookieJarAltSvcAndHstsFilesAsync" />), as curl 8.21.0
/// does (measured 2026-09-26, BL-237).
/// </para>
/// </remarks>
/// <param name="lateBoundDiagnosticLog">The log the authenticators were composed with, bound to the run's diagnostic log once it is open (BL-923); <see langword="null" /> when none was composed.</param>
/// <param name="parsesAsEchBuild">
/// Whether the command line is read as a curl built with ECH reads it (<see cref="CommandLineOptions.ActsAsEchBuild" />),
/// accepting <c>--ech</c>; off by default, as every reference build refuses it (ADR-0918). Tests and the conformance
/// harness turn it on to reach the hand-built ECH.
/// </param>
/// <param name="parsesAsNtlmBuild">
/// Whether the command line is read as a curl built with NTLM reads it (<see cref="CommandLineOptions.ActsAsNtlmBuild" />),
/// accepting <c>--ntlm</c>, <c>--proxy-ntlm</c> and <c>--no-proxy-ntlm</c> and keeping <c>CURLAUTH_NTLM</c> in <c>--anyauth</c>;
/// by default whatever the NTLM extension says (on unless <c>CURL_EXTENSIONS</c> is <c>0</c>, ADR-1644); <see langword="false" /> reads it as curl 8.24.0, which dropped NTLM, does (ADR-1641).
/// </param>
/// <param name="maxNoClobberNumber">The highest number <c>--no-clobber</c> tries (<see cref="NoClobberLimit" />); <see cref="NoClobberFileName.LastNumber" />, the default, as in curl's release build (ADR-1530, BL-6203).</param>
/// <param name="debugWriteOut">What <c>-w</c> prints in place of the clock, the measured values and the library version under curl's debug-build test variables; <see langword="null" />, the default, prints them as measured (ADR-0732, BL-2909).</param>
/// <param name="extensionOptions">The extensions' long options the parser reads where curl has no option of that name (ADR-1006); <see langword="null" />, the default, reads every registered extension's (<see cref="ExtensionCommandLineOptions.For" />). None is read under <c>CURL_EXTENSIONS=0</c>. Tests pass their own to reach an option no extension registers yet.</param>
/// <param name="argumentExpanders">The extensions' argument expanders, each replacing its option and value with curl arguments before the command line is parsed (ADR-1040); <see langword="null" />, the default, uses every registered one (<see cref="ExtensionArgumentExpanderCatalogue.Entries" />). None is used under <c>CURL_EXTENSIONS=0</c>. Tests pass their own to reach an expander no extension registers yet.</param>
/// <param name="parsesAsWindowsBuild">Whether the command line is read as curl's Windows Schannel build reads it (<see cref="CommandLineOptions.ActsAsWindowsSchannelBuild" />); <see langword="null" />, the default, reads it as this process's platform's build does. Tests pass <see langword="false" /> to reach the HTTP/2 options and <c>--ssl-sessions</c> on any platform.</param>
internal sealed partial class CurlCommandRunner(
    Func<CommandLineOptions, TransferDispatch> createTransferDispatch,
    IFileSystem fileSystem,
    IFileTimeSetter outputFileTimeSetter,
    Stream standardOutput,
    Stream standardError,
    Stream standardInput,
    bool runsOnWindows,
    int terminalColumns = TerminalColumns.Default,
    bool writesProgressMeter = false,
    bool standardOutputIsTerminal = false,
    MultipartFormBodyBuilder? formBodyBuilder = null,
    IWriteOutFileOpener? writeOutFileOpener = null,
    TimeProvider? timeProvider = null,
    WriteOutTimeDialect writeOutTimeDialect = WriteOutTimeDialect.WindowsCRuntime,
    IOutputPaths? outputPaths = null,
    IDataFileReader? configFileReader = null,
    DefaultConfigFileSearch? defaultConfigFileSearch = null,
    Func<string, string?>? readEnvironmentVariable = null,
    bool terminalRendersStyles = false,
    string? accountHomeDirectory = null,
    IAsyncDisposable? runConnectionCache = null,
    TlsSessionCache? tlsSessions = null,
    IExtendedAttributeWriter? extendedAttributeWriter = null,
    LateBoundDiagnosticLog? lateBoundDiagnosticLog = null,
    bool? parsesAsWindowsBuild = null,
    TimeProvider? hstsClock = null,
    bool hstsLearnsOverHttp = false,
    bool altSvcUsesOverHttp = false,
    TransferPerformer? transferPerformer = null,
    bool parsesAsQuicBuild = false,
    ICurlEngine? curlEngine = null,
    Func<Api.Options.EasyOptions, IReadOnlyList<EasySetopt>>? easySetoptsOf = null,
    DebugWriteOutStandIn? debugWriteOut = null,
    bool parsesAsEchBuild = false,
    bool? parsesAsNtlmBuild = null,
    IReadOnlyList<ExtensionOption>? extensionOptions = null,
    IReadOnlyList<IArgumentExpander>? argumentExpanders = null,
    int maxNoClobberNumber = NoClobberFileName.LastNumber)
{
    /// <summary>
    /// curl 8.21.0's message for a resumed transfer whose <c>-o</c> file cannot be opened
    /// for appending, measured on <c>-C 3 -o</c> naming a directory.
    /// </summary>
    internal const string WriteReceivedDataFailedMessage = "Failed writing received data to disk/application";

    /// <summary>
    /// Gets what reads the config files, every file an option names, and the IPFS gateway file:
    /// the reader the runner was given, else the disk, with <c>@-</c> read from the runner's own
    /// standard input rather than the process's (BL-2076).
    /// </summary>
    private IDataFileReader DataFileReader => configFileReader ?? DiskDataFileReader.ForProcess.WithStandardInput(() => standardInput);

    /// <summary>Reads a file through <see cref="DataFileReader" /> for the engine's lookups.</summary>
    /// <param name="path">The file's path.</param>
    /// <returns>The file's bytes, or <see langword="null" /> when it cannot be read.</returns>
    private byte[]? ReadDataFile(string path) => DataFileReader.TryReadFile(path, out byte[] contents) ? contents : null;

    /// <summary>
    /// Gets what chooses each transfer's credentials from the URL and the netrc file, reading it with
    /// <see cref="DataFileReader" /> and the home directory from the runner's environment (BL-505, BL-791).
    /// </summary>
    private TransferCredentialLookup CredentialLookup =>
        new(ReadDataFile, EnvironmentVariables, runsOnWindows, diagnosticLog);

    /// <summary>
    /// Reads no environment variable, created once with <see langword="new" /> so no use of it carries
    /// the compiler's method-group cache.
    /// </summary>
    private static readonly Func<string, string?> NoEnvironmentVariables = new(ReadNoEnvironmentVariable);

    /// <summary>
    /// Lists the <c>--ssl-sessions</c> file's load lines, created once with <see langword="new" /> so no
    /// use of it carries the compiler's method-group cache (BL-3837).
    /// </summary>
    private static readonly Func<TlsSessionCache, CommandLineOptions, IReadOnlyList<string>> LoadTlsSessionFileLines =
        new(TlsSessionFileLines.Load);

    /// <summary>
    /// Gets what reads an environment variable: the function the runner was given, else
    /// <see cref="NoEnvironmentVariables" />.
    /// </summary>
    private Func<string, string?> EnvironmentVariables => readEnvironmentVariable ?? NoEnvironmentVariables;

    /// <summary>The <c>-D</c> value that sends the header lines to standard output.</summary>
    private const string StandardOutputHeaderFile = "-";

    /// <summary>
    /// Where every standard error line of the run goes: the stream the runner was given, until
    /// <c>--stderr</c> replaces it with its file or standard output (<see cref="RedirectStandardErrorAsync" />).
    /// </summary>
    private Stream standardError = standardError;

    /// <summary><see cref="standardError" /> as it stands now, for the writer the extension hooks are lent, which is made before the runner is (BL-7340).</summary>
    internal Stream CurrentStandardError => standardError;

    /// <summary>
    /// Gets where <c>--stderr</c> sends standard error, behind the write gate the run puts in front of it before its
    /// first transfer, or <see langword="null" /> while standard error is the process's own. A program an extension starts has its
    /// standard error copied there (BL-7351).
    /// </summary>
    internal Stream? RedirectedStandardError =>
        standardErrorFile is not null || standardErrorIsStandardOutput ? standardError : null;

    /// <summary>
    /// What curl's C <c>stderr</c> is, where <c>-D %</c> writes: the stream the runner was given, until a
    /// <c>--stderr</c> file replaces it, as curl's <c>freopen</c> does; <c>--stderr -</c> leaves it alone
    /// (measured 2026-10-08, BL-1815 Notes).
    /// </summary>
    private Stream processStandardError = standardError;

    /// <summary><see cref="processStandardError" /> through <see cref="writeGate" />, where <c>-D %</c> writes.</summary>
    private Stream? gatedProcessStandardError;

    /// <summary>
    /// The full path of <see cref="standardErrorFile" />, which on Windows an <c>--etag-save</c> naming the
    /// same file cannot open (ADR-1221); <see langword="null" /> when no <c>--stderr</c> file is open.
    /// </summary>
    private string? standardErrorFileFullPath;

    /// <summary>The encoding of standard error lines that echo command-line text (a refused command line, a <c>-T</c> or <c>-o</c> file that cannot be opened): UTF-8 that keeps each escaped byte, on every platform, since Windows' curl is a Unicode build (ADR-1542; ADR-0840 and BL-3893 had the ANSI code page).</summary>
    private readonly Encoding commandLineEchoEncoding = CredentialEncoding.CommandLineText;

    /// <summary>The encoding of the runner's own standard error lines: UTF-8 on Windows, and off Windows UTF-8 that writes each <see cref="InvalidUtf8ByteEscape" /> surrogate as its raw byte, so a warning naming an output file such as <c>-o $'\xff.txt'</c> prints the byte FF as curl 8.18.0 does on Linux (BL-4032, ADR-0981).</summary>
    private readonly Encoding standardErrorTextEncoding = runsOnWindows ? Encoding.UTF8 : InvalidUtf8ByteEscape.Encoding;

    /// <summary>Builds each transfer's context on the runner's clock; gives a <c>telnet</c> transfer standard input and sends command-line header text as UTF-8 (ADR-0067, ADR-1542).</summary>
    private readonly TransferContextFactory transferContextFactory = new(standardInput, timeProvider, CredentialEncoding.CommandLineText);

    /// <summary>Builds each transfer's <c>-F</c> body; reads <c>@-</c> and <c>&lt;-</c> parts from standard input.</summary>
    private IReadOnlyDictionary<string, long>? formFileSizesBeforeTrace;

    /// <summary>The C runtime numbers <c>--create-dirs</c> and <c>-R</c> failures are worded in (BL-1433).</summary>
    private readonly CRuntimeErrorNumbers errorNumbers = CRuntimeErrorNumbers.For(runsOnWindows, OperatingSystem.IsMacOS());

    /// <summary>The clock the <c>-w</c> variables and <c>%time{format}</c> read.</summary>
    private readonly TimeProvider timeProvider = timeProvider ?? TimeProvider.System;

    /// <summary>What <c>-w</c> prints in place of the measured values under curl's debug-build test variables (ADR-0732, BL-2909).</summary>
    private readonly DebugWriteOutStandIn debugWriteOut = DebugWriteOutStandIn.OrNone(debugWriteOut);

    private static WriteOutTemplateRenderer CreateWriteOutRenderer(
        IWriteOutFileOpener? fileOpener, WriteOutTimeDialect timeDialect, DebugWriteOutStandIn debugWriteOut, TimeProvider? clock) =>
        new(
            new WriteFailureIgnoringWriteOutFileOpener(fileOpener ?? new RefusingWriteOutFileOpener()),
            writesLineFeedAsCrLf: false,
            timeDialect,
            debugWriteOut.ClockOr(clock ?? TimeProvider.System),
            InvalidUtf8ByteEscape.Encoding);

    /// <summary>
    /// The exit code and message of a transfer whose write to standard output failed, laid over the handler's
    /// result so <c>-w</c> still reports what arrived, as curl 8.22.0 does (BL-3170). Its message is compared by
    /// reference, so that <see cref="FormatErrorLine" /> prints <see cref="FailedWritingBodyLine" /> for it
    /// rather than a <c>curl: (23)</c> line.
    /// </summary>
    private static readonly TransferResult StandardOutputWriteFailure =
        new(CurlExitCode.WriteError, 0, "Failed writing body");

    /// <summary>libcurl's text for exit 23, which <c>-w %{errormsg}</c> gives when curl's tool, not libcurl, found the failed write.</summary>
    private const string WriteErrorDescription = "Failed writing received data to disk/application";

    /// <summary>
    /// The result of a resumed transfer whose <c>-o</c> file could not be opened for
    /// appending. It is compared by reference, so that <see cref="TransferAllAsync" /> stops
    /// before the remaining URLs, as curl 8.21.0 does.
    /// </summary>
    private static readonly TransferResult CannotOpenForResumeFailure =
        TransferResult.Failure(CurlExitCode.WriteError, WriteReceivedDataFailedMessage);

    /// <summary>
    /// The result of a transfer whose <c>-D</c> file could not be opened, measured on
    /// curl 8.21.0 with a read-only <c>-D</c> file: exit 23 with
    /// <see cref="WriteReceivedDataFailedMessage" />. It is compared by reference, so that
    /// <see cref="TransferAllAsync" /> stops before the remaining URLs, as curl does.
    /// </summary>
    private static readonly TransferResult CannotOpenHeaderFileFailure =
        TransferResult.Failure(CurlExitCode.WriteError, WriteReceivedDataFailedMessage);

    /// <summary>
    /// The result of a transfer whose <c>--create-dirs</c> directory could not be created,
    /// measured on curl 8.21.0 with a file in the way: exit 23 with
    /// <see cref="WriteReceivedDataFailedMessage" />, nothing sent. It is compared by reference, so that
    /// <see cref="TransferAllAsync" /> stops before the remaining URLs, as curl does.
    /// </summary>
    private static readonly TransferResult CannotCreateDirectoryFailure =
        TransferResult.Failure(CurlExitCode.WriteError, WriteReceivedDataFailedMessage);

    /// <summary>
    /// The result of a transfer whose <c>--create-dirs</c> directory for its <c>--etag-save</c> file could not be
    /// created. It is compared by reference: curl 8.24.0 then ends the run with exit 23 and reports the transfer
    /// neither with a failure line nor with <c>-w</c> (measured, BL-7542).
    /// </summary>
    private static readonly TransferResult CannotCreateEtagDirectoryFailure =
        TransferResult.Failure(CurlExitCode.WriteError, WriteReceivedDataFailedMessage);

    /// <summary>
    /// The result of a transfer skipped because its <c>--etag-save</c> file could not be created. It is
    /// compared by reference: the transfer is not reported, and a run without <c>-Z</c> whose every transfer
    /// was skipped ends with <see cref="NoTransferPerformedLine" /> and exit 26, as curl 8.21.0 does (measured
    /// 2026-09-29, BL-619 Notes).
    /// </summary>
    private static readonly TransferResult EtagSaveFileSkippedTransfer =
        TransferResult.Failure(CurlExitCode.ReadError, "no transfer performed");

    /// <summary>
    /// The result of a <c>-T</c> transfer whose URL <see cref="UploadTransferUrl" /> cannot parse:
    /// exit 3 with <see cref="UploadTransferUrl.MalformedUrlMessage" />, before anything else of the
    /// transfer, as curl 8.21.0 does (measured 2026-09-27, BL-030).
    /// </summary>
    private static readonly TransferResult UploadUrlMalformedFailure =
        TransferResult.Failure(CurlExitCode.UrlMalformat, UploadTransferUrl.MalformedUrlMessage);

    /// <summary>
    /// The result of an <c>ipfs://</c> or <c>ipns://</c> URL for which no gateway is configured:
    /// exit 37, whose <c>%{errormsg}</c> curl 8.21.0 prints as its generic text for the code
    /// (measured 2026-09-27, BL-240 Notes). It is compared by reference, so that
    /// <see cref="TransferAllAsync" /> stops before the remaining URLs, as curl does.
    /// </summary>
    private static readonly TransferResult IpfsGatewayDetectionFailure =
        TransferResult.Failure(IpfsGatewayFailure.GatewayDetectionFailed.ExitCode, "Could not read a file:// file");

    /// <summary>
    /// The result of <c>-O</c> or <c>--remote-name-all</c> on an <c>ipfs://</c> or <c>ipns://</c>
    /// URL: exit 1, <c>Unsupported protocol</c>, before any gateway is looked up, with no transfer
    /// number and no connection, as curl 8.21.0 does whether or not a gateway is given (measured
    /// 2026-09-27, BL-372 Notes). It is compared by reference, so that
    /// <see cref="TransferAllAsync" /> stops before the remaining URLs, as curl does.
    /// </summary>
    private static readonly TransferResult IpfsRemoteNameFailure =
        TransferResult.Failure(CurlExitCode.UnsupportedProtocol, "Unsupported protocol");

    /// <summary>
    /// The result of <c>-O</c> on a URL the URL API rejects: exit 3 after the "Failed to extract" line,
    /// ending the run (BL-5016).
    /// </summary>
    private static readonly TransferResult RemoteNameUrlMalformedFailure =
        TransferResult.Failure(CurlExitCode.UrlMalformat, "URL using bad/illegal format or missing URL");

    /// <summary>
    /// The result of <c>-O</c> on a URL whose scheme the URL API does not support: exit 1 after the
    /// "Failed to extract" line, ending the run (BL-5016).
    /// </summary>
    private static readonly TransferResult RemoteNameUnsupportedSchemeFailure =
        TransferResult.Failure(CurlExitCode.UnsupportedProtocol, "Unsupported protocol");

    /// <summary>
    /// The result of <c>-G</c> or <c>--url-query</c> on an <c>ipfs://</c> or <c>ipns://</c> URL:
    /// exit 1, whose <c>%{errormsg}</c> curl 8.21.0 prints as <c>Unsupported protocol</c>, before
    /// any gateway is looked up, with no transfer number and no connection (measured 2026-10-26,
    /// BL-3690 Notes). It is compared by reference, so that <see cref="TransferAllAsync" /> stops
    /// before the remaining URLs, as curl does, and its own line replaces the <c>curl: (1)</c> line.
    /// </summary>
    private static readonly TransferResult IpfsQueryFailure =
        TransferResult.Failure(CurlExitCode.UnsupportedProtocol, "Unsupported protocol");

    /// <summary>
    /// The result of <c>-G</c> or <c>--url-query</c> on a URL curl cannot parse: exit 3, whose <c>%{errormsg}</c> is
    /// curl's generic text for the code (STD-532, BL-7004). It is compared by reference, so that the run ends at it,
    /// and <see cref="WriteQueryRejectedLineAsync" />'s line replaces the <c>curl: (3)</c> line.
    /// </summary>
    private static readonly TransferResult QueryRejectedFailure =
        TransferResult.Failure(CurlExitCode.UrlMalformat, "URL using bad/illegal format or missing URL");

    /// <summary>
    /// The result of <c>-G</c> or <c>--url-query</c> on a URL of a scheme that is not served: exit 1 (BL-7268). Compared by
    /// reference and reported as <see cref="QueryRejectedFailure" /> is.
    /// </summary>
    private static readonly TransferResult QueryOnUnservedSchemeFailure =
        TransferResult.Failure(CurlExitCode.UnsupportedProtocol, "Unsupported protocol");

    /// <summary>
    /// The result of an <c>ipfs://</c> or <c>ipns://</c> URL whose gateway, or rewritten URL, curl
    /// rejects: exit 3, whose <c>%{errormsg}</c> curl 8.21.0 prints as its generic text for the
    /// code (measured 2026-09-27, BL-240 Notes). It is compared by reference, so that
    /// <see cref="TransferAllAsync" /> stops before the remaining URLs, as curl does.
    /// </summary>
    private static readonly TransferResult IpfsMalformedTargetUrlFailure =
        TransferResult.Failure(IpfsGatewayFailure.MalformedTargetUrl.ExitCode, "URL using bad/illegal format or missing URL");

    /// <summary>
    /// The result of an <c>ipfs://</c> or <c>ipns://</c> URL whose <c>--ipfs-gateway</c> is not a
    /// URL curl can parse: exit 43, whose <c>%{errormsg}</c> curl 8.21.0 prints as its generic
    /// text for the code (measured 2026-09-27, BL-403). It is compared by reference, so that
    /// <see cref="TransferAllAsync" /> stops before the remaining URLs, as curl does.
    /// </summary>
    private static readonly TransferResult IpfsMalformedGatewayOptionFailure =
        TransferResult.Failure(IpfsGatewayFailure.MalformedGatewayOption.ExitCode, "A libcurl function was given a bad argument");

    /// <summary>
    /// The result of a transfer whose <c>-T</c> file could not be opened, measured on curl 8.21.0
    /// with <c>-T nosuchfile</c>: exit 26 with <see cref="MultipartFormBodyBuilder.OpenFailedMessage" />.
    /// It is compared by reference, so that <see cref="TransferAllAsync" /> stops before the
    /// remaining URLs, as curl does.
    /// </summary>
    private static readonly TransferResult CannotOpenUploadFileFailure =
        TransferResult.Failure(CurlExitCode.ReadError, MultipartFormBodyBuilder.OpenFailedMessage);

    private static readonly TransferResult CannotOpenFormFileFailure =
        TransferResult.Failure(CurlExitCode.UploadFailed, MultipartFormBodyBuilder.OpenFailedMessage);

    /// <summary>
    /// Standard output, deferring a write failure as curl's stdio buffer does and recording
    /// it for the current transfer: every transfer's without <c>-Z</c>, and a <c>--trace -</c>
    /// dump's; under <c>-Z</c> each transfer has one of its own (task BL-773).
    /// </summary>
    private readonly StandardOutputFailureDeferringStream deferringStandardOutput = new(standardOutput);

    /// <summary>Each transfer's option group, URL and file facts, in the order they started, for the <c>--libcurl</c> file.</summary>
    private readonly List<LibcurlTransfer> libcurlTransfers = [];

    /// <summary>
    /// The state of the transfer the current asynchronous flow is running, set as each transfer
    /// starts, so that transfers running at once under <c>-Z</c> each see their own (ADR-0127).
    /// </summary>
    private readonly AsyncLocal<RunningTransferState?> runningTransfer = new();

    /// <summary>Gets the state of the transfer the current asynchronous flow is running.</summary>
    private RunningTransferState Running => runningTransfer.Value!;

    /// <summary>
    /// The gate every write to standard output and standard error goes through once the transfers
    /// start, so that transfers running at once under <c>-Z</c> never split each other's writes.
    /// </summary>
    private readonly WriteGate writeGate = new();

    /// <summary>Standard output through <see cref="writeGate" />, deferring a write failure as <see cref="deferringStandardOutput" /> does.</summary>
    private Stream? gatedDeferringStandardOutput;

    /// <summary>Gets standard output through <see cref="writeGate" />, deferring a write failure as <see cref="deferringStandardOutput" /> does.</summary>
    private Stream GatedDeferringStandardOutput => gatedDeferringStandardOutput ??= writeGate.Guard(deferringStandardOutput);

    /// <summary>The raw standard output through <see cref="writeGate" />, where <c>-D -</c> writes.</summary>
    private Stream? gatedStandardOutput;

    /// <summary>Gets the raw standard output through <see cref="writeGate" />, where <c>-D -</c> writes.</summary>
    private Stream GatedStandardOutput => gatedStandardOutput ??= writeGate.Guard(standardOutput);

    /// <summary>
    /// The state of the running <c>-Z</c> run; <see langword="null" /> when the transfers run one at a
    /// time, as they do without <c>-Z</c>.
    /// </summary>
    private ParallelRun? parallelRun;

    /// <summary>
    /// The result of the run's last transfer, which a later <c>-T</c> file that cannot be opened
    /// reports when it failed (<see cref="CannotOpenUploadFileResult" />); <see langword="null" />
    /// before the first.
    /// </summary>
    private TransferResult? previousTransferResult;

    /// <summary>
    /// Performs each attempt of a transfer under its watchdogs, following its redirects, and numbers the
    /// run's transfers and connections and keeps when its last serial attempt started, which
    /// <see cref="WaitForTransferStartRateAsync" /> measures <c>--rate</c> from (ADR-0506, BL-2282).
    /// </summary>
    private readonly TransferPerformer transferPerformer = TransferPerformer.GivenOrOnClock(transferPerformer, timeProvider, EasyErrorText);

    /// <summary>
    /// The engine whose easy handles perform each serial transfer's attempts (ADR-0552): the one the runner
    /// was given, else a <see cref="ManagedCurlEngine" /> on the runner's clock, behind the <c>Libcurl</c>
    /// library each handle is created from (ADR-0624).
    /// </summary>
    private readonly ToolCurlEngine engine = new(GivenOrManagedEngine(curlEngine, timeProvider));

    /// <summary>The <c>curl_easy_setopt</c> calls each transfer's easy options make on its handle (ADR-0631).</summary>
    private readonly Func<Api.Options.EasyOptions, IReadOnlyList<EasySetopt>> easySetoptsOf = GivenOrCommandLineSetopts(easySetoptsOf);

    /// <summary>The setopt calls given, else <see cref="EasySetoptsFromCommandLine.Of" />.</summary>
    /// <param name="easySetoptsOf">The calls given, or <see langword="null" />.</param>
    /// <returns>The calls.</returns>
    private static Func<Api.Options.EasyOptions, IReadOnlyList<EasySetopt>> GivenOrCommandLineSetopts(Func<Api.Options.EasyOptions, IReadOnlyList<EasySetopt>>? easySetoptsOf) =>
        easySetoptsOf ?? EasySetoptsFromCommandLine.Of;

    /// <summary>
    /// The results of transfers whose <c>curl_easy_setopt</c> calls libcurl refused, which end the run as curl's
    /// tool ends it, compared by reference.
    /// </summary>
    private readonly ConcurrentDictionary<TransferResult, bool> setoptFailures = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// The engine the runner was given, else a <see cref="ManagedCurlEngine" /> on <paramref name="timeProvider" />,
    /// or the system clock, with curl's easy error text.
    /// </summary>
    /// <param name="curlEngine">The engine given, or <see langword="null" />.</param>
    /// <param name="timeProvider">The runner's clock, or <see langword="null" /> for the system's.</param>
    /// <returns>The engine.</returns>
    private static ICurlEngine GivenOrManagedEngine(ICurlEngine? curlEngine, TimeProvider? timeProvider) =>
        curlEngine ?? new ManagedCurlEngine(timeProvider ?? TimeProvider.System, null, EasyErrorText);

    /// <summary>
    /// The run's HSTS cache, shared by every transfer of every option group and on with or without
    /// <c>--hsts</c>, as curl 8.21.0's tool shares one through its share handle: an <c>https</c>
    /// response's <c>Strict-Transport-Security</c> switches a later <c>http</c> URL or redirect to the
    /// same host to <c>https</c> (measured 2026-09-29, BL-621 Notes; ADR-0218). Made on first use, on
    /// the run's clock, writing to the run's diagnostic log (BL-921); it learns over plain <c>http</c>
    /// too only when the runner was made with <c>hstsLearnsOverHttp</c> (ADR-0494).
    /// </summary>
    private HstsTransferPolicy Hsts => LazyInitializer.EnsureInitialized(ref hsts, () => new HstsTransferPolicy(hstsClock ?? timeProvider, diagnosticLog, hstsLearnsOverHttp));

    /// <summary>The run's HSTS cache once <see cref="Hsts" /> has made it.</summary>
    private HstsTransferPolicy? hsts;

    /// <summary>
    /// Whether any transfer of the run has been reported (<see cref="ReportAsync" />); a run without
    /// <c>-Z</c> with none whose transfers were skipped ends with <see cref="NoTransferPerformedLine" />.
    /// </summary>
    private bool anyTransferReported;

    /// <summary>
    /// The option group of the run's last transfer skipped for its <c>--etag-save</c> file
    /// (<see cref="EtagSaveFileSkippedTransfer" />); <see langword="null" /> while none was.
    /// </summary>
    private CommandLineOptions? lastSkippedTransferGroup;

    /// <summary>
    /// The URL a transfer skipped for its <c>--etag-save</c> file left for the next option group to transfer: the
    /// skipped transfer's group and its <c>%{urlnum}</c>; <see langword="null" /> while there is none.
    /// </summary>
    private (CommandLineOptions Group, int UrlNumber)? urlLeftBySkippedTransfer;

    /// <summary>
    /// The failure <see cref="CannotOpenUploadFileResult" /> made from a failed earlier transfer,
    /// compared by reference, so that <see cref="EndsTheRun" /> stops the run after it as after
    /// <see cref="CannotOpenUploadFileFailure" />; <see langword="null" /> until it makes one.
    /// </summary>
    private TransferResult? cannotOpenUploadFileAfterFailure;

    /// <summary>
    /// The <c>%{xfer_id}</c> of the running <c>-:</c> / <c>--next</c> option group's first transfer,
    /// which truncates the group's <c>-D</c> file: curl 8.21.0 opens each group's <c>-D</c> file anew, so
    /// <c>-D h A --next -D h B</c> left only B's head in <c>h</c> (measured 2026-09-28, BL-509 Notes).
    /// </summary>
    private long firstTransferIdOfGroup;

    /// <summary>The option groups that run after the running one, in order; empty for the last.</summary>
    private IReadOnlyList<CommandLineOptions> laterGroups = [];

    /// <summary>
    /// Whether a transfer of this run has switched standard output to binary mode, as one set up to
    /// send its body to standard output, or to discard it under <c>--out-null</c>, does.
    /// </summary>
    private bool standardOutputSwitchedToBinary;

    /// <summary>
    /// Where this run's <c>-v</c>, <c>--trace</c> and <c>--trace-ascii</c> output goes, opened once the
    /// first command-line URL has parsed as a glob and closed after the last transfer.
    /// </summary>
    private TransferEventOutput transferEventOutput = TransferEventOutput.None;

    /// <summary>
    /// The first URL's <c>-T</c> file and its size before the run's trace file opened, or
    /// <see langword="null" /> when none was sized (<see cref="SizeUploadBeforeTraceFileOpensAsync" />).
    /// </summary>
    private (string Path, long Length)? uploadSizedBeforeTrace;

    /// <summary>
    /// The standard error <see cref="transferEventOutput" /> writes through, which each transfer's
    /// <see cref="RunningTransferState.Progress" /> holds once the handler reports the transfer done and
    /// <see cref="WriteProgressAsync" /> releases after the meter's end (task BL-411);
    /// <see langword="null" /> until it is opened.
    /// </summary>
    private HoldableStream? eventStandardError;

    /// <summary>Whether the last <c>--stderr -</c> redirect makes standard error standard output (BL-5040).</summary>
    private bool standardErrorIsStandardOutput;

    /// <summary>
    /// Where the runner writes its own <c>cli</c> and <c>runner</c> diagnostic lines: the run's log once
    /// it is open, <see cref="NoDiagnosticLog.Instance" /> until then.
    /// </summary>
    private IDiagnosticLog diagnosticLog = NoDiagnosticLog.Instance;

    /// <summary>
    /// Runs <paramref name="arguments" /> to completion: parses them, writes the parser's warnings,
    /// runs the accepted command line or prints its refusal, and closes the run's diagnostic log and
    /// <c>--stderr</c> file whatever the outcome.
    /// </summary>
    /// <param name="arguments">The command-line arguments, without the program name.</param>
    /// <returns>The process exit code.</returns>
    internal async Task<int> RunAsync(IReadOnlyList<string> arguments)
    {
        IReadOnlyList<string> expandedArguments;
        try
        {
            expandedArguments = ExpandedArguments(arguments);
        }
        catch (ArgumentExpansionException failure)
        {
            // An extension could not turn its option into arguments: the run ends before any transfer (ADR-1040); it is a command-line refusal, so the try-help line follows.
            await WriteErrorLinesAsync(["curl: " + failure.Message, CommandLineRefusal.TryHelpLine]).ConfigureAwait(false);
            return (int)failure.ExitCode;
        }

        RecordingDataFileReader parseFileReader = new(DataFileReader);
        CommandLineParseResult parsed = ParseCommandLine(expandedArguments, parseFileReader);

        return await ThenCleanUpAsync(RunWarnedAsync(parsed, parseFileReader.FilesTried), CloseRunOutputsAsync).ConfigureAwait(false);
    }

    /// <summary>
    /// Writes the parser's warning lines, following its <c>--stderr</c> redirects, then runs the parse result.
    /// </summary>
    /// <param name="parsed">The parse result.</param>
    /// <param name="filesTriedWhileParsing">The files the parse tried to read, in order, and whether each was read.</param>
    /// <returns>The process exit code.</returns>
    private async Task<int> RunWarnedAsync(CommandLineParseResult parsed, IReadOnlyList<(string Path, bool WasRead)> filesTriedWhileParsing)
    {
        await WriteWarningLinesRedirectingStandardErrorAsync(parsed).ConfigureAwait(false);

        return await RunParsedAsync(parsed, filesTriedWhileParsing).ConfigureAwait(false);
    }

    /// <summary>
    /// Closes the run's diagnostic log and then its <c>--stderr</c> file.
    /// </summary>
    /// <returns>A task that completes when both are closed.</returns>
    private async Task CloseRunOutputsAsync()
    {
        await CloseDiagnosticLogAsync().ConfigureAwait(false);
        await CloseStandardErrorFileAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Waits for <paramref name="work" /> to end, however it ends, then runs <paramref name="cleanUp" />,
    /// then gives the work's result or throws its exception: a <c>finally</c> block, without the
    /// branches the compiler writes to rethrow after an awaited one, which no test can take (BL-1356).
    /// As with a <c>finally</c> block, an exception from <paramref name="cleanUp" /> replaces the work's.
    /// </summary>
    /// <typeparam name="T">The work's result.</typeparam>
    /// <param name="work">The work, already started.</param>
    /// <param name="cleanUp">What runs once the work has ended.</param>
    /// <returns>The work's result.</returns>
    private static async Task<T> ThenCleanUpAsync<T>(Task<T> work, Func<Task> cleanUp)
    {
        // WhenAny completes when the work ends, faulted or cancelled included, without throwing,
        // so the clean-up runs before the awaited result rethrows.
        await Task.WhenAny(work).ConfigureAwait(false);
        await cleanUp().ConfigureAwait(false);

        return await work.ConfigureAwait(false);
    }

    /// <summary>
    /// Runs a parsed command line, for <see cref="RunAsync" />, once its warning lines are written
    /// and standard error is where its <c>--stderr</c> options send it: a refused one prints the
    /// refusal's lines, an accepted one the config-file note and then the run.
    /// </summary>
    /// <param name="parsed">The parse result.</param>
    /// <param name="filesTriedWhileParsing">The files the parse tried to read, in order, and whether each was read, for the diagnostic log.</param>
    /// <returns>The process exit code.</returns>
    private async Task<int> RunParsedAsync(CommandLineParseResult parsed, IReadOnlyList<(string Path, bool WasRead)> filesTriedWhileParsing)
    {
        await WriteConfigFileHelpPagesAsync(parsed.ConfigFileHelpSubjects).ConfigureAwait(false);
        if (!parsed.IsAccepted)
        {
            await WriteRefusalAsync(parsed.Refusal, parsed.NotedDefaultConfigFile, parsed.OptionsReadBeforeRefusal).ConfigureAwait(false);
            await WriteOutOfContinueAtRefusalAsync(parsed.Refusal, parsed.OptionsReadBeforeRefusal).ConfigureAwait(false);
            await CreateOutputFileOfContinueAtRefusalAsync(parsed.Refusal, parsed.OptionsReadBeforeRefusal).ConfigureAwait(false);
            await WriteLibcurlSourceOfNoUrlRefusalAsync(parsed.Refusal, parsed.OptionsReadBeforeRefusal).ConfigureAwait(false);

            return (int)parsed.Refusal.ExitCode;
        }

        await WriteDefaultConfigFileNoteAsync(parsed.NotedDefaultConfigFile).ConfigureAwait(false);
        await OpenDiagnosticLogAsync(parsed, filesTriedWhileParsing).ConfigureAwait(false);

        if (await RefuseLaterMethodConflictAsync(parsed).ConfigureAwait(false) is { } conflictExitCode)
        {
            return conflictExitCode;
        }

        // curl 8.21.0 refuses a later -:/--next group only once the groups before it have run
        // (test686: "htdhdhdtp://localhost --next" exits 2).
        return parsed.RefusalAfterGroups is { } refusalAfterGroups
            ? await RunBeforeRefusedGroupAsync(parsed, refusalAfterGroups).ConfigureAwait(false)
            : await RunAcceptedAsync(parsed.Options, parsed.Groups, parsed.WarningLinesAfterTransfers).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs an accepted command line, for <see cref="RunAsync" />, once standard error is where
    /// <c>--stderr</c> sends it. <c>--ai-help</c>, the information options (<see cref="InformationLines" />)
    /// and an option's manual section (<c>--help &lt;option&gt;</c>) are answered with no transfer; otherwise
    /// the groups are transferred, the <c>--libcurl</c> source is written whether or not they succeeded,
    /// and the parser's warning lines meant for after the transfers are written last.
    /// </summary>
    /// <param name="options">The accepted command line's first option group.</param>
    /// <param name="groups">The option groups to run, <paramref name="options" /> first.</param>
    /// <param name="warningLinesAfterTransfers">The parser's warning lines printed after the transfers.</param>
    /// <returns>
    /// The process exit code: the transfers' (<see cref="TransferAllGroupsAsync" />), or
    /// <see cref="CurlExitCode.FailedInit" /> when a group's request methods conflict.
    /// </returns>
    private async Task<int> RunAcceptedAsync(
        CommandLineOptions options,
        IReadOnlyList<CommandLineOptions> groups,
        IReadOnlyList<string> warningLinesAfterTransfers)
    {
        if (options.AiHelpRequested)
        {
            await WriteAiHelpAsync(options.AiHelpSubject).ConfigureAwait(false);

            return (int)CurlExitCode.Ok;
        }

        if (InformationLines(options) is { } informationLines)
        {
            await WriteStandardOutputLinesAsync(informationLines).ConfigureAwait(false);
            return (int)CurlExitCode.Ok;
        }

        if (CurlHelpText.IsOptionSubject(options.HelpSubject))
        {
            await WriteOptionManualSectionAsync(options.HelpSubject!).ConfigureAwait(false);

            return (int)CurlExitCode.Ok;
        }

        CurlExitCode? transfersExitCode = await TransferAllGroupsAsync(groups).ConfigureAwait(false);
        await WriteLibcurlSourceAsync(options).ConfigureAwait(false);
        if (transfersExitCode is not { } exitCode)
        {
            return (int)CurlExitCode.FailedInit;
        }

        await WriteErrorLinesAsync(warningLinesAfterTransfers).ConfigureAwait(false);

        return (int)exitCode;
    }

    /// <summary>
    /// The results, compared by reference, after which no further URL is transferred whatever
    /// the options: a resumed <c>-o</c> file, a <c>-T</c> or <c>-D</c> file that cannot be opened,
    /// a <c>--create-dirs</c> directory that cannot be created, an IPFS URL that cannot be
    /// rewritten or asked for its remote name, and an <c>--interface</c> value, <c>--ech</c> mode or
    /// <c>-U</c> user libcurl refuses when curl sets it.
    /// </summary>
    private static readonly HashSet<TransferResult> RunEndingFailures = new(ReferenceEqualityComparer.Instance)
    {
        CannotOpenForResumeFailure,
        CannotOpenUploadFileFailure,
        CannotOpenFormFileFailure,
        CannotOpenHeaderFileFailure,
        CannotCreateDirectoryFailure,
        CannotCreateEtagDirectoryFailure,
        IpfsGatewayDetectionFailure,
        IpfsMalformedGatewayOptionFailure,
        IpfsMalformedTargetUrlFailure,
        IpfsRemoteNameFailure,
        RemoteNameUrlMalformedFailure,
        RemoteNameUnsupportedSchemeFailure,
        IpfsQueryFailure,
        QueryRejectedFailure,
        QueryOnUnservedSchemeFailure,
        UploadUrlMalformedFailure,
        TransferPerformer.InterfaceSetoptFailure,
        TransferPerformer.EchSetoptFailure,
        TransferProxySelection.NulInProxyUserFailure,
    };

    /// <summary>The refusals curl's tool makes of a URL or an option value while it sets a transfer up, compared by reference.</summary>
    private static readonly HashSet<TransferResult> SetUpRefusals = new(ReferenceEqualityComparer.Instance)
    {
        QueryRejectedFailure,
        QueryOnUnservedSchemeFailure,
        UploadUrlMalformedFailure,
        RemoteNameUrlMalformedFailure,
        RemoteNameUnsupportedSchemeFailure,
        TransferPerformer.InterfaceSetoptFailure,
        TransferPerformer.EchSetoptFailure,
        TransferProxySelection.NulInProxyUserFailure,
    };
}
