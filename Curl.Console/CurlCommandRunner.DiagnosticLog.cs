using System.Globalization;
using Curl.Cli;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// The diagnostic log of one run: opening it, what it records of the command line, closing it.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// The run's diagnostic log (ADR-0222), which owns the <c>--log-file</c>; <see langword="null" />
    /// until an accepted command line opens it.
    /// </summary>
    private RunDiagnosticLog? runDiagnosticLog;

    /// <summary>
    /// Opens the run's diagnostic log from the accepted command line's <c>--log-level</c> and
    /// <c>--log-file</c> once standard error is where <c>--stderr</c> sends it, hands it to every
    /// transfer's context, and logs the command line: a <c>--log-file</c> that cannot be opened writes
    /// <see cref="RunDiagnosticLog.LogFileOpenFailedPrefix" />'s warning, even under <c>-s</c>, and the run
    /// carries on without a log (ADR-0222, decision 4).
    /// </summary>
    /// <param name="parsed">The accepted parse result.</param>
    /// <param name="filesTriedWhileParsing">The files the parse tried to read, in order, and whether each was read.</param>
    /// <returns>A task that completes when the log is open and the command line logged.</returns>
    private async Task OpenDiagnosticLogAsync(CommandLineParseResult parsed, IReadOnlyList<(string Path, bool WasRead)> filesTriedWhileParsing)
    {
        CommandLineOptions options = parsed.Options!;
        runDiagnosticLog = await RunDiagnosticLog
            .OpenAsync(options.DiagnosticLogLevel, options.DiagnosticLogFile, fileSystem, () => standardError, timeProvider, Environment.NewLine, writeGate)
            .ConfigureAwait(false);
        if (runDiagnosticLog.LogFileOpenFailed)
        {
            await WriteErrorLineAsync(RunDiagnosticLog.LogFileOpenFailedPrefix + options.DiagnosticLogFile).ConfigureAwait(false);
        }

        diagnosticLog = options.Silent
            ? runDiagnosticLog.Log
            : ExtensionWarningDiagnosticLog.OverStandardError(runDiagnosticLog.Log, () => standardError, standardErrorTextEncoding);
        transferContextFactory.DiagnosticLog = diagnosticLog;
        transferContextFactory.HstsStore = hstsClock is null ? Hsts : new ClockOverridingHstsStore(Hsts, hstsClock);
        lateBoundDiagnosticLog?.Bind(diagnosticLog);
        LogCommandLine(parsed, filesTriedWhileParsing);
    }

    /// <summary>
    /// Logs the accepted command line: <c>info</c> its option groups and URLs, <c>verbose</c> each file
    /// the parse tried to read (<c>.curlrc</c> candidates, <c>-K</c> and <c>@file</c> values) by path, saying
    /// whether it was read, and <c>warning</c> each
    /// of the parser's <c>Warning: </c> lines, already printed.
    /// </summary>
    /// <param name="parsed">The accepted parse result.</param>
    /// <param name="filesTriedWhileParsing">The files the parse tried to read, in order, and whether each was read.</param>
    private void LogCommandLine(CommandLineParseResult parsed, IReadOnlyList<(string Path, bool WasRead)> filesTriedWhileParsing)
    {
        foreach (string warning in parsed.WarningLines.Where(IsWarningLine))
        {
            diagnosticLog.Write(DiagnosticLogLevel.Warning, DiagnosticLogComponents.Cli, warning);
        }

        if (diagnosticLog.IsEnabled(DiagnosticLogLevel.Info))
        {
            diagnosticLog.Write(
                DiagnosticLogLevel.Info,
                DiagnosticLogComponents.Cli,
                string.Create(CultureInfo.InvariantCulture, $"command line accepted: {parsed.Groups.Count} option groups, {parsed.Groups.Sum(group => group.Urls.Count)} URLs"));
        }

        LogFilesTriedWhileParsing(filesTriedWhileParsing);
    }

    /// <summary>
    /// Logs, at <c>verbose</c>, each file the parse tried to read, by path, and whether it was read.
    /// </summary>
    /// <param name="filesTriedWhileParsing">The files the parse tried to read, in order, and whether each was read.</param>
    private void LogFilesTriedWhileParsing(IReadOnlyList<(string Path, bool WasRead)> filesTriedWhileParsing)
    {
        if (!diagnosticLog.IsEnabled(DiagnosticLogLevel.Verbose))
        {
            return;
        }

        foreach ((string path, bool wasRead) in filesTriedWhileParsing)
        {
            diagnosticLog.Write(DiagnosticLogLevel.Verbose, DiagnosticLogComponents.Cli, $"{(wasRead ? "read" : "could not read")} file '{path}' while parsing the command line");
        }
    }

    /// <summary>
    /// Tells whether a standard-error line is one of curl's <c>Warning: </c> lines.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns><see langword="true" /> when it starts with <c>Warning: </c>.</returns>
    private static bool IsWarningLine(string line) => line.StartsWith("Warning: ", StringComparison.Ordinal);

    /// <summary>
    /// Closes the run's diagnostic log, and with it the <c>--log-file</c>, if one was opened.
    /// </summary>
    /// <returns>A task that completes when the log is closed.</returns>
    private async Task CloseDiagnosticLogAsync()
    {
        if (runDiagnosticLog is not null)
        {
            await runDiagnosticLog.DisposeAsync().ConfigureAwait(false);
        }
    }
}
