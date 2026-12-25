using Curl.Cli;
using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// The stream wrappers of --limit-rate, --no-buffer and --use-ascii.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Holds <paramref name="output" /> at the <c>--limit-rate</c> with a
    /// <see cref="RateLimitedStream" /> on the runner's clock; a rate of zero, like no rate,
    /// sets no limit, as it does to curl. A <c>file</c> URL is never limited: curl 8.24.0 copies a
    /// local file at full speed whatever the rate (STD-484, BL-6890).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="url">The URL being downloaded.</param>
    /// <param name="output">The attempt's body output.</param>
    /// <returns>The limited stream, or <paramref name="output" /> when there is no limit.</returns>
    private Stream RateLimited(CommandLineOptions options, CurlUrl url, Stream output) =>
        options.LimitRate is > 0 and long bytesPerSecond && url.Scheme != "file"
            ? new RateLimitedStream(output, bytesPerSecond, timeProvider)
            : output;

    /// <summary>
    /// Flushes <paramref name="output" /> after every write with a <see cref="FlushEachWriteStream" />
    /// under <c>-N</c> / <c>--no-buffer</c>, as curl 8.21.0 flushes each write then.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="output">The attempt's body output.</param>
    /// <returns>The flushing stream, or <paramref name="output" /> when buffering is on.</returns>
    private static Stream FlushedEachWriteUnderNoBuffer(CommandLineOptions options, Stream output) =>
        options.NoBuffer ? new FlushEachWriteStream(output) : output;

    /// <summary>
    /// Writes a body sent to standard output in text mode on Windows under <c>-B</c> /
    /// <c>--use-ascii</c>, each line feed as CR LF, until an earlier or concurrent transfer has
    /// switched standard output to binary mode (<see cref="TextModeUntilBinaryStream" />). curl
    /// 8.21.0's Schannel build wrote <c>-B</c>'s <c>l1\nl2\r\n</c> as <c>l1\r\nl2\r\r\n</c>, its
    /// <c>-I</c> and <c>-i</c> header lines ending <c>\r\r\n</c>, and a <c>-B</c> transfer after
    /// one without it unchanged (measured 2026-10-01, BL-961 Notes).
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="output">Standard output.</param>
    /// <returns>The text-mode stream, or <paramref name="output" /> without <c>-B</c> or off Windows.</returns>
    private Stream InTextModeUnderUseAscii(CommandLineOptions options, Stream output) =>
        runsOnWindows && options.UseAscii ? new TextModeUntilBinaryStream(output, () => standardOutputSwitchedToBinary) : output;
}
