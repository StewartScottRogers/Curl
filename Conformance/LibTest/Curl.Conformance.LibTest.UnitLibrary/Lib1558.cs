using System.Globalization;
using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Info;
using Libcurl.Misc.ErrorText;
using Libcurl.Options;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib1558.c</c> (curl 8.24.0): the case's <c>file://</c> URL fetched with <c>CURLOPT_RANGE</c> <c>2-99</c> and
/// <c>6-99</c>, each followed by <c>Range R: N</c> (<c>CURLINFO_CONTENT_LENGTH_DOWNLOAD_T</c>); <c>CURLINFO_PROTOCOL</c>
/// written in hex as <c>Protocol: N</c>; a transfer whose write callback takes 200 ms against a 100 ms timeout, which must
/// end <c>CURLE_OPERATION_TIMEDOUT</c> after the program appended 32768 bytes to the file in <c>libtest_arg2</c>; and a
/// transfer whose header callback truncates that file, which must end <c>CURLE_PARTIAL_FILE</c>. A failing perform of a range
/// writes <c>curl_easy_perform() returned N (TEXT)</c> on stderr and ends with its code; a timeout or premature end that
/// ends otherwise writes its line and ends with <see cref="LibTestErrorCodes.Failure"/>.
/// </summary>
/// <param name="timeProvider">The clock behind the slow write callback's 200 ms wait.</param>
public sealed class Lib1558(TimeProvider timeProvider) : ILibTest
{
    /// <summary>The <c>CURLOPT_RANGE</c> values the program fetches in turn: <c>ranges</c>.</summary>
    public static readonly IReadOnlyList<string> Ranges = ["2-99", "6-99"];

    /// <summary>How many bytes the program appends to the file before the timeout transfer.</summary>
    public const int AppendedByteCount = 32768;

    /// <summary>How long the slow write callback waits on its first call, in milliseconds.</summary>
    public const int SlowWriteMilliseconds = 200;

    private readonly TimeProvider timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    /// <inheritdoc/>
    public string ProgramName => "lib1558";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken)
    {
        var clock = new LibTestClock(timeProvider);
        return LibTestRun.WithMacroLibraryAsync(context, (steps, library) => TestAsync(context, steps, library, clock, cancellationToken));
    }

    /// <summary>The program's body after <c>global_init</c>.</summary>
    /// <param name="context">The program's context.</param>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="library">The initialized library.</param>
    /// <param name="clock">The program's clock, which the slow write callback waits on.</param>
    /// <param name="cancellationToken">Stops the transfer.</param>
    /// <returns>A task that completes when the program reaches <c>curl_global_cleanup</c>.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static async ValueTask TestAsync(LibTestContext context, LibTestSteps steps, CurlLibrary library, LibTestClock clock, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(clock);
        if (!steps.EasyInit(library, out CurlEasy? easy))
        {
            return;
        }

        await using (easy.ConfigureAwait(false))
        {
            // Libcurl refuses no option these programs set, so upstream's easy_setopt() checks are left out.
            _ = steps.EasySetOptions(easy, [(CurlOption.Writedata, context.StandardOutput), (CurlOption.Url, context.Url)])
                && await FetchRangesAsync(context, steps, easy, cancellationToken).ConfigureAwait(false)
                && WriteProtocol(context, steps, easy)
                && await ExpectTimeoutAsync(context, steps, easy, clock, cancellationToken).ConfigureAwait(false)
                && await ExpectPrematureEndAsync(context, steps, easy, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async ValueTask<bool> FetchRangesAsync(LibTestContext context, LibTestSteps steps, CurlEasy easy, CancellationToken cancellationToken)
    {
        foreach (string range in Ranges)
        {
            _ = steps.EasySetOption(easy, CurlOption.Range, range);
            steps.Result = await easy.PerformAsync(cancellationToken).ConfigureAwait(false);
            if (Failed(context, steps.Result, "curl_easy_perform"))
            {
                return false;
            }

            // CURLINFO_CONTENT_LENGTH_DOWNLOAD_T cannot fail on a live handle in Libcurl, so upstream's silent exit is left out.
            _ = easy.GetInfo(CurlInfo.ContentLengthDownloadT, out object? length);
            using StreamWriter output = LibTestRun.StandardOutputWriter(context);
            output.Write(string.Create(CultureInfo.InvariantCulture, $"Range {range}: {Convert.ToInt64(length, CultureInfo.InvariantCulture)}\n"));
        }

        return true;
    }

    private static bool WriteProtocol(LibTestContext context, LibTestSteps steps, CurlEasy easy)
    {
        _ = steps.EasySetOption(easy, CurlOption.Range, null);

        // CURLINFO_PROTOCOL cannot fail on a live handle in Libcurl, so its curl_easy_getinfo() line is left out.
        _ = easy.GetInfo(CurlInfo.Protocol, out object? protocol);
        using StreamWriter output = LibTestRun.StandardOutputWriter(context);
        output.Write($"Protocol: {Convert.ToInt64(protocol, CultureInfo.InvariantCulture):x}\n");
        return true;
    }

    private static async ValueTask<bool> ExpectTimeoutAsync(LibTestContext context, LibTestSteps steps, CurlEasy easy, LibTestClock clock, CancellationToken cancellationToken)
    {
        if (!LibTestArgumentFile.TryWrite(context.Argument2, new string('x', AppendedByteCount), append: true))
        {
            steps.Result = LibTestErrorCodes.Failure;
            return false;
        }

        int calls = 0;
        WriteCallback slowWrite = data =>
        {
            if (calls++ > 0)
            {
                return WriteCallbackResult.Error;
            }

            clock.Wait(SlowWriteMilliseconds);
            return data.Length;
        };

        _ = steps.EasySetOptions(easy, [(CurlOption.Buffersize, 1024L), (CurlOption.Writefunction, slowWrite), (CurlOption.TimeoutMs, 100L)]);
        steps.Result = await easy.PerformAsync(cancellationToken).ConfigureAwait(false);
        return steps.Result == CurlCode.OperationTimedOut || EndedWrongly(context, steps, $"file timeout returned {(int)steps.Result}, expected TIMEDOUT\n");
    }

    private static async ValueTask<bool> ExpectPrematureEndAsync(LibTestContext context, LibTestSteps steps, CurlEasy easy, CancellationToken cancellationToken)
    {
        HeaderCallback truncate = header => LibTestArgumentFile.TryWrite(context.Argument2, string.Empty, append: false) ? header.Length : WriteCallbackResult.Error;

        _ = steps.EasySetOptions(easy, [(CurlOption.TimeoutMs, 0L), (CurlOption.Writefunction, null), (CurlOption.Writedata, context.StandardOutput), (CurlOption.Headerfunction, truncate)]);
        steps.Result = await easy.PerformAsync(cancellationToken).ConfigureAwait(false);
        if (steps.Result != CurlCode.PartialFile)
        {
            return EndedWrongly(context, steps, $"premature EOF returned {(int)steps.Result}, expected PARTIAL_FILE\n");
        }

        steps.Result = CurlCode.Ok;
        return true;
    }

    private static bool EndedWrongly(LibTestContext context, LibTestSteps steps, string line)
    {
        context.StandardError.Write(line);
        steps.Result = LibTestErrorCodes.Failure;
        return false;
    }

    private static bool Failed(LibTestContext context, CurlCode code, string call)
    {
        if (code == CurlCode.Ok)
        {
            return false;
        }

        context.StandardError.Write($"{call}() returned {(int)code} ({CurlErrorText.Easy(code)})\n");
        return true;
    }
}
