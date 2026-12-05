using System.Globalization;
using System.Text;
using Curl.Cli;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// The curl: (N) error line and the certificate help block.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// The line curl 8.21.0's own write callback prints, with no <c>(23)</c>, when standard
    /// output is closed or its reader has gone and the body fits its stdio buffer; measured on
    /// <c>telnet</c> and <c>file</c> transfers.
    /// </summary>
    internal const string FailedWritingBodyLine = "curl: Failed writing body";

    /// <summary>
    /// The line curl 8.18.0 prints, its prefix doubled, when a successful transfer's <c>-o</c>
    /// file cannot be flushed as it is closed (<c>fclose</c> failing on <c>/dev/full</c>, measured
    /// 2026-10-26, CGR-026).
    /// </summary>
    internal const string OutputFileCloseFailureLine = "curl: curl: (23) Failed writing body";

    /// <summary>
    /// Writes the five lines curl 8.21.0's command-line tool prints on standard error after
    /// the <c>curl: (60)</c> line (its <c>CURL_CA_CERT_ERRORMSG</c>), identical in the Schannel
    /// and OpenSSL builds (ADR-0009), each followed by <see cref="Environment.NewLine" />.
    /// Printed only where the error line is, so <c>-s</c> without <c>-S</c> prints neither.
    /// </summary>
    /// <returns>A task that completes when the lines are flushed.</returns>
    private async Task WriteCertificateHelpBlockAsync()
    {
        string newLine = Environment.NewLine;
        string text =
            "More details here: https://curl.se/docs/sslcerts.html" + newLine
            + newLine
            + "curl failed to verify the legitimacy of the server and therefore could not" + newLine
            + "establish a secure connection to it. To learn more about this situation and" + newLine
            + "how to fix it, please visit the webpage mentioned above." + newLine;

        byte[] bytes = Encoding.UTF8.GetBytes(text);
        await standardError.WriteAsync(bytes).ConfigureAwait(false);
        await standardError.FlushAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Tells whether failure lines are printed: always, unless <c>-s</c> was given without <c>-S</c>.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <returns><see langword="true" /> when failure lines are printed.</returns>
    private static bool ShowsErrors(CommandLineOptions options) => !options.Silent || options.ShowError;

    /// <summary>
    /// Formats the line printed for a failed transfer that carries a message, with the message
    /// cut to curl's error buffer (<see cref="Curl.Engine.CurlErrorBuffer" />). A bad glob's lines are not
    /// cut: curl's tool formats them itself (measured 2026-09-27, BL-380 Notes).
    /// </summary>
    /// <param name="result">The failed transfer's result.</param>
    /// <returns>The line <see cref="FormatErrorLine" /> gives for the cut message.</returns>
    private static string FormatTransferErrorLine(TransferResult result) =>
        FormatErrorLine(result, Curl.Engine.CurlErrorBuffer.Truncate(result.ErrorMessage));

    /// <summary>
    /// Formats the line printed for a failure that carries a message.
    /// </summary>
    /// <param name="result">The failure's result.</param>
    /// <param name="message">The message to print.</param>
    /// <returns>
    /// <see cref="FailedWritingBodyLine" /> when standard output could not be written;
    /// <see cref="OutputFileCloseFailureLine" /> when the <c>-o</c> file could not be flushed as it closed;
    /// otherwise <c>curl: (N) &lt;message&gt;</c>.
    /// </returns>
    private static string FormatErrorLine(TransferResult result, string? message)
    {
        if (ReferenceEquals(result.ErrorMessage, StandardOutputWriteFailure.ErrorMessage))
        {
            return FailedWritingBodyLine;
        }

        if (ReferenceEquals(result.ErrorMessage, DeferredOutputFileStream.CloseFailureMessage))
        {
            return OutputFileCloseFailureLine;
        }

        string code = ((int)result.ExitCode).ToString(CultureInfo.InvariantCulture);

        return $"curl: ({code}) {message}";
    }
}
