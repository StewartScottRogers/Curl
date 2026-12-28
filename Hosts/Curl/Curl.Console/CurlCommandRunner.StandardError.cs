using Curl.Cli;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// --stderr: redirecting standard error before the run and closing the file after it.
internal sealed partial class CurlCommandRunner
{
    /// <summary>The <c>--stderr</c> value that sends standard error to standard output.</summary>
    private const string StandardOutputStandardErrorFile = "-";

    /// <summary>
    /// What curl 8.21.0 prints, before the file name, when the <c>--stderr</c> file cannot be opened:
    /// its <c>warnf</c> prefix in front of a message that carries the prefix already (measured
    /// 2026-09-27, BL-410 Notes).
    /// </summary>
    internal const string StandardErrorFileOpenFailedPrefix = "Warning: Warning: Failed to open ";

    /// <summary>
    /// The file the last successful <c>--stderr</c> opened, which the runner closes when a later one
    /// replaces it or the run ends; <see langword="null" /> when none is open.
    /// </summary>
    private Stream? standardErrorFile;

    /// <summary>
    /// Writes the parser's warning lines, carrying out each <c>--stderr</c> at its place among them,
    /// as curl 8.21.0 opens the file while it parses the option: the lines before it go where
    /// standard error went until then, the lines after it where it sends them
    /// (<see cref="RedirectStandardErrorAsync" />).
    /// </summary>
    /// <param name="parsed">The parse result, accepted or refused.</param>
    /// <returns>A task that completes when every warning line is flushed.</returns>
    /// <remarks>
    /// Measured 2026-09-27 (BL-410, BL-476): <c>--stderr se -H nocolon</c> writes the <c>-H</c>
    /// warning to <c>se</c>, <c>-H nocolon --stderr se</c> to standard error, and
    /// <c>--stderr a -H x --stderr b</c> to <c>a</c>, with the rest in <c>b</c>.
    /// </remarks>
    private async Task WriteWarningLinesRedirectingStandardErrorAsync(CommandLineParseResult parsed)
    {
        int written = 0;
        foreach (StandardErrorRedirect redirect in parsed.StandardErrorRedirects)
        {
            await WriteErrorLinesAsync([.. parsed.WarningLines.Take(redirect.WarningLinesBefore).Skip(written)]).ConfigureAwait(false);
            written = redirect.WarningLinesBefore;
            await RedirectStandardErrorAsync(redirect).ConfigureAwait(false);
        }

        await WriteErrorLinesAsync([.. parsed.WarningLines.Skip(written)]).ConfigureAwait(false);
    }

    /// <summary>
    /// Sends everything the runner writes to standard error from here on where one <c>--stderr</c>
    /// says: <c>-</c> to standard output, any other name to that file, truncated, closing the file an
    /// earlier <c>--stderr</c> opened. A file that cannot be opened prints curl 8.21.0's doubled
    /// <see cref="StandardErrorFileOpenFailedPrefix" /> warning, unless <c>-s</c> came before the
    /// option, and leaves standard error where it was.
    /// </summary>
    /// <param name="redirect">The <c>--stderr</c> option.</param>
    /// <returns>A task that completes when standard error has moved or the warning is flushed.</returns>
    /// <remarks>
    /// Measured 2026-09-27 (BL-410 Notes): <c>--stderr adir -s</c> prints the warning,
    /// <c>-s --stderr adir</c> prints nothing, and <c>--stderr a --stderr adir</c> writes it to <c>a</c>.
    /// </remarks>
    private async Task RedirectStandardErrorAsync(StandardErrorRedirect redirect)
    {
        standardErrorIsStandardOutput = redirect.File == StandardOutputStandardErrorFile;
        if (redirect.File == StandardOutputStandardErrorFile)
        {
            await CloseStandardErrorFileAsync().ConfigureAwait(false);
            // As for a --stderr file, a failed write is ignored (STD-642).
            standardError = new WriteFailureIgnoringStream(standardOutput);
            return;
        }

        FileOpenResult opened = await fileSystem
            .OpenForWriteAsync(redirect.File, FileWriteMode.Truncate, DeferredOutputFileStream.CreateMode, CancellationToken.None)
            .ConfigureAwait(false);
        if (opened.Content is not { } file)
        {
            if (!redirect.Silent)
            {
                await WriteErrorLineAsync(StandardErrorFileOpenFailedPrefix + redirect.File).ConfigureAwait(false);
            }

            return;
        }

        // curl writes to the file through its freopen'ed stderr and ignores every failed write
        // and close, so a full device leaves the exit code the transfer's (CGR-026, BL-3830).
        await CloseStandardErrorFileAsync().ConfigureAwait(false);
        WriteFailureIgnoringStream errorFile = new(file);
        standardError = errorFile;
        standardErrorFile = errorFile;
        standardErrorFileFullPath = Path.GetFullPath(redirect.File);
        processStandardError = errorFile;
    }

    /// <summary>
    /// Closes the file the last successful <c>--stderr</c> opened, if it is still open.
    /// </summary>
    /// <returns>A task that completes when the file is closed.</returns>
    private async Task CloseStandardErrorFileAsync()
    {
        if (standardErrorFile is not null)
        {
            await standardErrorFile.DisposeAsync().ConfigureAwait(false);
            standardErrorFile = null;
            standardErrorFileFullPath = null;
        }
    }
}
