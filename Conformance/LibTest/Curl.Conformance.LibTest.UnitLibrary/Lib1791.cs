using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Options;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib1791.c</c>: sets <c>CURLOPT_POSTFIELDSIZE_LARGE</c> to 0 and <c>CURLOPT_COPYPOSTFIELDS</c> to an empty
/// string, then duplicates the handle and cleans both up. Libcurl's <c>curl_easy_duphandle</c> always answers a
/// handle, so upstream's <c>TEST_ERR_FAILURE</c> branch is left out and the program ends with <c>CURLE_OK</c>.
/// </summary>
public sealed class Lib1791 : ILibTest
{
    /// <inheritdoc/>
    public string ProgramName => "lib1791";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken) =>
        LibTestRun.WithLibraryAsync(context, TestAsync);

    /// <summary>The program's body after <c>curl_global_init</c>.</summary>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="library">The initialized library.</param>
    /// <returns>A task that completes when the program reaches <c>curl_global_cleanup</c>.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static async ValueTask TestAsync(LibTestSteps steps, CurlLibrary library)
    {
        ArgumentNullException.ThrowIfNull(steps);
        if (!steps.EasyInitOrMajorBad(library, out CurlEasy? easy))
        {
            return;
        }

        await using (easy.ConfigureAwait(false))
        {
            _ = easy.SetOption(CurlOption.PostfieldsizeLarge, 0L);
            _ = easy.SetOption(CurlOption.Copypostfields, string.Empty);
            await easy.DupHandle().DisposeAsync().ConfigureAwait(false);
        }
    }
}
