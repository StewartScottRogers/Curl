using Curl.Cli;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// Whether and when standard output is switched to binary mode.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Tells whether <paramref name="transfer" /> switches standard output to binary mode, as curl
    /// does for a transfer with no <c>-o</c> or remote name whose <c>-D</c> file, if any, could be
    /// opened: one sending its body to standard output, or discarding it under <c>--out-null</c>
    /// (<c>--out-null u -w "%{http_code}\n"</c> wrote LF, measured 2026-09-28, BL-495 Notes). An
    /// IPFS URL that could not be rewritten counts: curl 8.21.0 wrote its <c>-w</c> line feed as LF
    /// without <c>-o</c> and as CR LF with one (measured 2026-09-27, BL-240 Notes). A transfer
    /// under <c>-B</c> / <c>--use-ascii</c> never does: curl leaves standard output in text mode
    /// for it (measured 2026-10-01, BL-961 Notes). A transfer under <c>-D -</c> always does, even
    /// under <c>-B</c> and even when it fails: curl sets standard output to binary for the header
    /// output as it sets the transfer up (ADR-0443, BL-1816).
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="result">The transfer's result.</param>
    /// <returns><see langword="true" /> when standard output is now in binary mode.</returns>
    private static bool SwitchesStandardOutputToBinary(CommandLineOptions options, UrlTransfer transfer, TransferResult result) =>
        DumpsHeadersToStandardOutput(options)
        || (!options.UseAscii && !transfer.WritesToFile
            && !ReferenceEquals(result, CannotOpenHeaderFileFailure)
            && !ReferenceEquals(result, UploadUrlMalformedFailure));

    /// <summary>
    /// Tells whether the option group sends its header lines to standard output (<c>-D -</c>).
    /// </summary>
    /// <param name="options">The option group.</param>
    /// <returns><see langword="true" /> under <c>-D -</c>.</returns>
    private static bool DumpsHeadersToStandardOutput(CommandLineOptions options) =>
        options.DumpHeaderFile == StandardOutputHeaderFile;

    /// <summary>
    /// Gives the output entry of the URL at <paramref name="index" />: the parser gives every URL
    /// one, at the URL's own position, whether or not an output option was paired with it.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="index">The URL's position on the command line.</param>
    /// <returns>The entry.</returns>
    private static UrlOutput UrlOutputOf(CommandLineOptions options, int index) => options.UrlOutputs[index];

    /// <summary>
    /// Tells whether the URL at <paramref name="index" /> saves its body to a file: an <c>-o</c>
    /// name other than <c>-</c>, or the remote name.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="index">The URL's position on the command line.</param>
    /// <returns><see langword="true" /> when the body goes to a file.</returns>
    private static bool WritesToFile(CommandLineOptions options, int index) =>
        UrlOutputOf(options, index) is { FileName: not null and not UrlTransfer.StandardOutputFileName } or { UsesRemoteName: true };

    /// <summary>
    /// Tells whether any URL after the one at <paramref name="index" /> switches standard output
    /// to binary mode: one that saves no file, sending its body to standard output or discarding
    /// it under <c>--out-null</c>.
    /// </summary>
    /// <param name="options">The running option group.</param>
    /// <param name="index">The URL's position in its option group.</param>
    /// <returns>
    /// <see langword="true" /> when a later URL of the group, or any URL of a later group, saves no
    /// file: curl 8.21.0 wrote <c>-o NUL -w "%{exitcode}\n" A --next B</c>'s line feed as LF, and as
    /// CR LF with <c>-o NUL</c> in the second group too (measured 2026-09-28, BL-509 Notes).
    /// </returns>
    private bool LaterUrlSwitchesStandardOutputToBinary(CommandLineOptions options, int index) =>
        UrlFromSwitchesStandardOutputToBinary(options, index + 1)
        || Running.LaterGroups.Any(group => UrlFromSwitchesStandardOutputToBinary(group, 0));

    /// <summary>
    /// Tells whether any URL of <paramref name="options" /> from <paramref name="first" /> on saves no file.
    /// </summary>
    /// <param name="options">The option group.</param>
    /// <param name="first">The position of the first URL looked at.</param>
    /// <returns>
    /// <see langword="true" /> when one of those URLs saves no file, unless under <c>-B</c>, which
    /// leaves standard output in text mode; and always when there is one under <c>-D -</c>.
    /// </returns>
    private static bool UrlFromSwitchesStandardOutputToBinary(CommandLineOptions options, int first)
    {
        for (int later = first; later < options.Urls.Count; later++)
        {
            if (DumpsHeadersToStandardOutput(options) || (!options.UseAscii && !WritesToFile(options, later)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Tells whether the <c>-w</c> output of the URL at <paramref name="index" /> reaches
    /// standard output in binary mode, its line feeds unchanged.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="index">The URL's position on the command line.</param>
    /// <param name="standardOutputSwitchedToBinary">Whether this or an earlier transfer switched standard output to binary mode.</param>
    /// <param name="endsTheRun">Whether this transfer is the run's last.</param>
    /// <returns>
    /// Always <see langword="true" /> off Windows. On Windows, <see langword="true" /> when this or
    /// an earlier transfer switched standard output to binary mode, or when the run goes on and a later
    /// URL has no <c>-o</c> or remote name: curl 8.21.0 holds the <c>-w</c> text in its stdio buffer, and the
    /// later transfer switches standard output to binary before the buffer is written out.
    /// Measured on 2026-09-26: <c>-o NUL -o NUL -w "%{exitcode}\n" f f g</c>, with <c>g</c> to
    /// standard output, writes <c>0\n0\n</c> before <c>g</c>'s body. A later transfer whose
    /// resumed <c>-o</c> file cannot be opened stops the run before that URL, which curl reports as
    /// CR LF and this reports as LF; that case is not modelled. After a skipped glob URL of several URLs
    /// (<see cref="NoteSkippedGlob" />) no later URL is transferred, so none switches it.
    /// </returns>
    private bool IsStandardOutputBinaryForWriteOut(
        CommandLineOptions options,
        int index,
        bool standardOutputSwitchedToBinary,
        bool endsTheRun) =>
        !runsOnWindows
        || standardOutputSwitchedToBinary
        || ((!endsTheRun || parallelRun is not null)
            && urlNumberOfSkippedGlob is null
            && LaterUrlSwitchesStandardOutputToBinary(options, index));
}
