using Curl.Api.Codes;
using Libcurl.Options;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Mime;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib3596.c</c> (a unit check built as a libtest, curl 8.23.0): a mime structure nested deeper than libcurl's 40
/// levels, with a sibling part holding a <c>curl_mime_data_cb</c> free callback, is set as <c>CURLOPT_MIMEPOST</c> of
/// a handle that has <c>argv[1]</c> as its URL. <c>curl_easy_duphandle</c> must answer <see langword="null"/> without
/// calling the free callback, <c>curl_easy_perform</c> must answer <c>CURLE_TOO_LARGE</c>, a second duplicate must fail
/// again, and the callback must be called once, by <c>curl_mime_free</c> of the root. The result is the failure count
/// (<c>UNITTEST_END_SIMPLE</c>).
/// </summary>
public sealed class Lib3596 : ILibTest
{
    private const int Levels = 50;

    /// <inheritdoc/>
    public string ProgramName => "lib3596";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken) =>
        LibTestRun.WithLibraryAsync(context, (steps, library) => TestAsync(context, steps, library));

    /// <summary>The program's body after the library is initialized.</summary>
    /// <param name="context">The program's context.</param>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="library">The initialized library.</param>
    /// <returns>A task that completes at the program's cleanup.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static async ValueTask TestAsync(LibTestContext context, LibTestSteps steps, CurlLibrary library)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(library);
        var check = new LibTestAssertions(context.StandardError);
        int freeCount = 0;
        if (!steps.EasyInitOrMajorBad(library, out CurlEasy? easy))
        {
            return;
        }

        CurlMime root = library.MimeInit();
        _ = check.FailUnless(root.AddPart().SetDataCallback(0, ReadNothing, null, () => freeCount++) == CurlCode.Ok, "curl_mime_data_cb failed", "result == CURLE_OK");
        BuildNestedLevels(check, library, root);
        await using (easy.ConfigureAwait(false))
        {
            await RunHandleAsync(check, easy, context.Url, root, () => freeCount).ConfigureAwait(false);
        }

        root.Dispose();
        _ = check.FailUnless(freeCount == 1, "free callback not invoked during root cleanup", "callback_free_count == 1");
        steps.Result = check.FailuresAsResult;
    }

    /// <summary>
    /// <c>result = curl_easy_setopt(...); fail_unless(result == CURLE_OK, ...)</c> for each option, each set only while
    /// every one before it was.
    /// </summary>
    /// <param name="check">Counts and reports failed checks.</param>
    /// <param name="easy">The handle.</param>
    /// <param name="options">The options, their values and the message of each one's <c>fail_unless</c>.</param>
    /// <returns>The code of the last option set; <see cref="CurlCode.Ok"/> when every one was.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static CurlCode SetOptionsWhileOk(LibTestAssertions check, CurlEasy easy, IEnumerable<(CurlOption Option, object? Value, string Message)> options)
    {
        ArgumentNullException.ThrowIfNull(check);
        ArgumentNullException.ThrowIfNull(easy);
        ArgumentNullException.ThrowIfNull(options);
        CurlCode result = CurlCode.Ok;
        foreach (var (option, value, message) in options)
        {
            result = result == CurlCode.Ok ? easy.SetOption(option, value) : result;
            _ = check.FailUnless(result == CurlCode.Ok, message, "result == CURLE_OK");
        }

        return result;
    }

    /// <summary><c>test_cb_read</c>: a read callback that has no data to give.</summary>
    /// <param name="buffer">The buffer to fill, which it leaves as it is.</param>
    /// <returns>0.</returns>
    public static long ReadNothing(Span<byte> buffer) => 0;

    // The 50 nested handles, each the subparts of the last one's new part.
    private static void BuildNestedLevels(LibTestAssertions check, CurlLibrary library, CurlMime root)
    {
        CurlMime current = root;
        for (int level = 0; level < Levels; level++)
        {
            CurlMimePart part = current.AddPart();
            CurlMime sub = library.MimeInit();
            _ = check.FailUnless(part.SetSubParts(sub) == CurlCode.Ok, "curl_mime_subparts failed", "result == CURLE_OK");
            current = sub;
        }
    }

    // The URL, the MIME post, the duplicate that must fail, the perform that must answer CURLE_TOO_LARGE and the second duplicate.
    private static async ValueTask RunHandleAsync(LibTestAssertions check, CurlEasy easy, string? url, CurlMime root, Func<int> freeCount)
    {
        CurlCode result = SetOptionsWhileOk(check, easy, [(CurlOption.Url, url, "CURLOPT_URL failed"), (CurlOption.Mimepost, root, "CURLOPT_MIMEPOST failed")]);
        if (result == CurlCode.Ok)
        {
            await using CurlEasy? duplicate = easy.DupHandleOrNull();
            _ = check.FailUnless(duplicate is null, "curl_easy_duphandle unexpectedly succeeded for nested mime", "dup == NULL");
            _ = check.FailUnless(freeCount() == 0, "free callback invoked during failed duphandle rollback", "callback_free_count == 0");
            result = await easy.PerformAsync().ConfigureAwait(false);
        }

        _ = check.FailUnless(result == CurlCode.TooLarge, "deeply nested mime did not fail with CURLE_TOO_LARGE", "result == CURLE_TOO_LARGE");
        await using CurlEasy? second = easy.DupHandleOrNull();
        _ = check.FailUnless(second is null, "curl_easy_duphandle unexpectedly succeeded after perform", "dup == NULL");
        _ = check.FailUnless(freeCount() == 0, "free callback invoked after perform duphandle", "callback_free_count == 0");
    }
}
