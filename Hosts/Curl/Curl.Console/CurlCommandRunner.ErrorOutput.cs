using System.Text;
using Curl.Cli;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// Writing warning, refusal and error lines.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Writes each of <paramref name="lines" /> to standard error in the runner's standard error text encoding, in order.
    /// </summary>
    /// <param name="lines">The lines, without terminators.</param>
    /// <returns>A task that completes when every line is flushed.</returns>
    private Task WriteErrorLinesAsync(IReadOnlyList<string> lines) => WriteErrorLinesAsync(lines, standardErrorTextEncoding);

    /// <summary>
    /// Writes a refused command line's lines to standard error: in <see cref="commandLineEchoEncoding" />
    /// when they echo command-line text, as UTF-8 when they echo a config file's
    /// (<see cref="CommandLineRefusal.EchoesConfigFileText" />, ADR-0840). Bytes of a <c>-K</c> file name that are
    /// not UTF-8 are written as they were given (BL-7708).
    /// </summary>
    /// <param name="refusal">The refusal.</param>
    /// <returns>A task that completes when every line is flushed.</returns>
    private Task WriteRefusalLinesAsync(CommandLineRefusal refusal) =>
        WriteErrorLinesAsync(refusal.StandardErrorLines, refusal.EchoesConfigFileText ? SurrogateEscapeUtf8.Encoding : commandLineEchoEncoding);

    /// <summary>
    /// Writes each of <paramref name="lines" /> to standard error in <paramref name="encoding" />, in order.
    /// </summary>
    /// <param name="lines">The lines, without terminators.</param>
    /// <param name="encoding">The encoding of the bytes written.</param>
    /// <returns>A task that completes when every line is flushed.</returns>
    private async Task WriteErrorLinesAsync(IReadOnlyList<string> lines, Encoding encoding)
    {
        foreach (string line in lines)
        {
            await WriteErrorLineAsync(line, encoding).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Writes a refused command line's lines and, where curl 8.21.0 prints it, the default config
    /// file's note: before the lines for a refusal curl meets at transfer setup
    /// (<see cref="CommandLineRefusal.FoundAtTransferSetup" />), after them for one it meets while
    /// reading the command line (measured 2026-09-27, BL-352). A refusal met at transfer setup
    /// also loads the <c>--ssl-sessions</c> file before its lines and saves it after them, as
    /// curl 8.22.0's <c>operate</c> loads it before <c>run_all_transfers</c> and saves it after
    /// (gap finding GF-0090, BL-2333).
    /// </summary>
    /// <param name="refusal">The refusal.</param>
    /// <param name="notedDefaultConfigFile">The default config file to announce, or <see langword="null" /> for none.</param>
    /// <param name="optionsRead">The options read before the refusal, which name the <c>--ssl-sessions</c> file.</param>
    /// <returns>A task that completes when everything is flushed.</returns>
    private async Task WriteRefusalAsync(CommandLineRefusal refusal, string? notedDefaultConfigFile, CommandLineOptions optionsRead)
    {
        if (refusal.FoundAtTransferSetup)
        {
            await WriteDefaultConfigFileNoteAsync(notedDefaultConfigFile).ConfigureAwait(false);
            await WriteTlsSessionLinesAsync(optionsRead, LoadTlsSessionFileLines).ConfigureAwait(false);
            await WriteRefusalLinesAsync(refusal).ConfigureAwait(false);
            await WriteTlsSessionLinesAsync(optionsRead, (sessions, options) => TlsSessionFileLines.Save(sessions, options, runsOnWindows)).ConfigureAwait(false);
        }
        else
        {
            await WriteRefusalLinesAsync(refusal).ConfigureAwait(false);
            await WriteDefaultConfigFileNoteAsync(notedDefaultConfigFile).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Writes curl 8.21.0's <c>Note: Read config file from '&lt;path&gt;'</c> for the default config
    /// file, wrapped at <c>terminalColumns</c>, when there is one to announce
    /// (<see cref="CommandLineParseResult.NotedDefaultConfigFile" />: one was read and <c>-v</c> or a
    /// <c>--trace</c> option is on and <c>-s</c> is not; measured 2026-09-27, BL-243, and on curl 8.22.0, BL-2173).
    /// </summary>
    /// <param name="path">The default config file to announce, or <see langword="null" /> for none.</param>
    /// <returns>A task that completes when the note, if any, is flushed.</returns>
    private async Task WriteDefaultConfigFileNoteAsync(string? path)
    {
        if (path is not null)
        {
            await WriteErrorPiecesAsync(WarningLineWrapper.WrapNoteText($"Read config file from '{path}'", terminalColumns))
                .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Writes <paramref name="line" /> to standard error as UTF-8, wrapped at
    /// <c>terminalColumns</c> by <see cref="WarningLineWrapper" /> when it is a
    /// <c>Warning: </c> line, each piece followed by <see cref="Environment.NewLine" />.
    /// </summary>
    /// <param name="line">The line, without a terminator.</param>
    /// <returns>A task that completes when the line is flushed.</returns>
    private Task WriteErrorLineAsync(string line) => WriteErrorLineAsync(line, standardErrorTextEncoding);

    /// <summary>
    /// Writes <paramref name="line" /> to standard error in <paramref name="encoding" />, wrapped as
    /// <see cref="WriteErrorLineAsync(string)" /> wraps it.
    /// </summary>
    /// <param name="line">The line, without a terminator.</param>
    /// <param name="encoding">The encoding of the bytes written.</param>
    /// <returns>A task that completes when the line is flushed.</returns>
    private Task WriteErrorLineAsync(string line, Encoding encoding)
    {
        if (IsWarningLine(line))
        {
            diagnosticLog.Write(DiagnosticLogLevel.Warning, DiagnosticLogComponents.Runner, line);
        }

        return WriteErrorPiecesAsync(WarningLineWrapper.WrapLine(line, terminalColumns), encoding);
    }

    /// <summary>
    /// Writes <paramref name="text" /> to standard error as UTF-8, with no terminator added.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>A task that completes when the text is flushed.</returns>
    private async Task WriteErrorTextAsync(string text)
    {
        await standardError.WriteAsync(Encoding.UTF8.GetBytes(text)).ConfigureAwait(false);
        await standardError.FlushAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Writes <paramref name="pieces" /> to standard error as UTF-8, each followed by
    /// <see cref="Environment.NewLine" />, in one write.
    /// </summary>
    /// <param name="pieces">The lines, already wrapped, without terminators.</param>
    /// <returns>A task that completes when the lines are flushed.</returns>
    private Task WriteErrorPiecesAsync(IReadOnlyList<string> pieces) => WriteErrorPiecesAsync(pieces, standardErrorTextEncoding);

    /// <summary>
    /// Writes <paramref name="pieces" /> to standard error in <paramref name="encoding" />, each followed by
    /// <see cref="Environment.NewLine" />, in one write.
    /// </summary>
    /// <param name="pieces">The lines, already wrapped, without terminators.</param>
    /// <param name="encoding">The encoding of the bytes written.</param>
    /// <returns>A task that completes when the lines are flushed.</returns>
    private async Task WriteErrorPiecesAsync(IReadOnlyList<string> pieces, Encoding encoding)
    {
        StringBuilder text = new();
        foreach (string piece in pieces)
        {
            text.Append(piece).Append(Environment.NewLine);
        }

        byte[] bytes = encoding.GetBytes(text.ToString());
        await standardError.WriteAsync(bytes).ConfigureAwait(false);
        await standardError.FlushAsync().ConfigureAwait(false);
    }
}
