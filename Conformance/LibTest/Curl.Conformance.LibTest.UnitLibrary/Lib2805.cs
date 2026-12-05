using Curl.Api.Callbacks;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Options;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib2805.c</c>: one FTP wildcard transfer of the case's URL with a <c>CURLOPT_FNMATCH_FUNCTION</c> that writes
/// <c>match: '…' against pattern '…'</c> to stdout and matches every file, and a timeout of <c>TEST_HANG_TIMEOUT</c>.
/// A failing transfer writes <c>curl_easy_perform() failed N</c> to stderr and is the answer; the checks of
/// <c>easy_setopt</c>, which cannot fail here, are left out.
/// </summary>
public sealed class Lib2805 : ILibTest
{
    /// <inheritdoc/>
    public string ProgramName => "lib2805";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken) =>
        LibTestRun.WithLibraryAsync(context, (steps, library) => TestAsync(context, steps, library, cancellationToken));

    /// <summary>The program's body after <c>curl_global_init</c>.</summary>
    /// <param name="context">The program's context.</param>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="library">The initialized library.</param>
    /// <param name="cancellationToken">Stops the transfer.</param>
    /// <returns>A task that completes when the program reaches its cleanup.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static async ValueTask TestAsync(LibTestContext context, LibTestSteps steps, CurlLibrary library, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(steps);
        if (!steps.EasyInitOrMajorBad(library, out CurlEasy? easy))
        {
            return;
        }

        await using (easy.ConfigureAwait(false))
        {
            Stream output = context.StandardOutput;
            steps.EasySetOptions(
                easy,
                [
                    (CurlOption.Writedata, context.StandardOutput),
                    (CurlOption.Url, context.Url),
                    (CurlOption.Wildcardmatch, 1L),
                    (CurlOption.FnmatchFunction, (FileNameMatchCallback)((pattern, name) => Match(output, pattern, name))),
                    (CurlOption.TimeoutMs, LibTestClock.TestHangTimeoutMilliseconds),
                ]);
            if (!await steps.EasyPerformAsync(easy, cancellationToken).ConfigureAwait(false))
            {
                context.StandardError.Write($"curl_easy_perform() failed {(int)steps.Result}\n");
            }
        }
    }

    /// <summary><c>fnmatch2805</c>: writes the string and pattern to stdout and matches.</summary>
    /// <param name="output">The program's stdout.</param>
    /// <param name="pattern">The wildcard pattern.</param>
    /// <param name="name">The file name.</param>
    /// <returns><see cref="FileNameMatchResult.Match"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="output"/> is <see langword="null"/>.</exception>
    public static FileNameMatchResult Match(Stream output, string pattern, string name)
    {
        ArgumentNullException.ThrowIfNull(output);
        output.Write(System.Text.Encoding.UTF8.GetBytes($"match: '{name}' against pattern '{pattern}'\n"));
        return FileNameMatchResult.Match;
    }
}
