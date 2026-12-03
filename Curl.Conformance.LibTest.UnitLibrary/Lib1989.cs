using Curl.Api.Codes;
using Curl.Api.EngineContracts.Url;
using Libcurl.Global;
using Libcurl.Url;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib1989.c</c> (a unit check built as a libtest, curl 8.23.0): a URL parsed from <c>example.com/path</c> with
/// <c>CURLU_GUESS_SCHEME</c> refuses its scheme under <c>CURLU_NO_GUESS_SCHEME</c> (<c>CURLUE_NO_SCHEME</c>), and so
/// must a <c>curl_url_dup</c> of it: the duplicate keeps that the scheme was only guessed. The result is the failure
/// count (<c>UNITTEST_END_SIMPLE</c>).
/// </summary>
public sealed class Lib1989 : ILibTest
{
    /// <inheritdoc/>
    public string ProgramName => "lib1989";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken) =>
        LibTestRun.WithLibraryAsync(context, (steps, library) => TestAsync(context, steps, library));

    /// <summary>The program's body after the library is initialized.</summary>
    /// <param name="context">The program's context.</param>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="library">The initialized library.</param>
    /// <returns>A completed task: the program makes no transfer.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static ValueTask TestAsync(LibTestContext context, LibTestSteps steps, CurlLibrary library)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(steps);
        var check = new LibTestAssertions(context.StandardError);
        if (steps.UrlInit(library, out CurlUrlHandle? url))
        {
            using (url)
            {
                CurlUrlCode set = url.Set(CurlUrlPart.Url, "example.com/path", CurlUrlFlags.GuessScheme);
                _ = check.FailUnless(set == CurlUrlCode.Ok, "curl_url_set with CURLU_GUESS_SCHEME failed", "uc == CURLUE_OK");
                CurlUrlCode original = url.Get(CurlUrlPart.Scheme, CurlUrlFlags.NoGuessScheme, out _);
                _ = check.FailUnless(original == CurlUrlCode.NoScheme, "original handle did not reject guessed scheme", "uc == CURLUE_NO_SCHEME");
                using CurlUrlHandle duplicate = url.Duplicate();
                CurlUrlCode copy = duplicate.Get(CurlUrlPart.Scheme, CurlUrlFlags.NoGuessScheme, out _);
                _ = check.FailUnless(copy == CurlUrlCode.NoScheme, "duplicated handle did not reject guessed scheme", "uc == CURLUE_NO_SCHEME");
            }

            steps.Result = check.FailuresAsResult;
        }

        return ValueTask.CompletedTask;
    }
}
