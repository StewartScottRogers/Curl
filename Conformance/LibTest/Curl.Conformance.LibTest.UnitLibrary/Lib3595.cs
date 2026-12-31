using Curl.Api.Codes;
using Libcurl.Global;
using Libcurl.Mime;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib3595.c</c> (a unit check built as a libtest, curl 8.23.0): a mime structure of 50 levels, each part holding the
/// next level as its subparts, is freed from its root without recursing through every level. The result is the failure
/// count (<c>UNITTEST_END_SIMPLE</c>).
/// </summary>
public sealed class Lib3595 : ILibTest
{
    private const int Levels = 50;

    /// <inheritdoc/>
    public string ProgramName => "lib3595";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken) =>
        LibTestRun.WithLibraryAsync(context, (steps, library) => TestAsync(context, steps, library));

    /// <summary>The program's body after the library is initialized.</summary>
    /// <param name="context">The program's context.</param>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="library">The initialized library.</param>
    /// <param name="handleCreated">Told every mime handle the program creates, the root first, so a caller can see that freeing the root freed them all.</param>
    /// <returns>A completed task: the program makes no transfer.</returns>
    /// <exception cref="ArgumentNullException">An argument other than <paramref name="handleCreated"/> is <see langword="null"/>.</exception>
    public static ValueTask TestAsync(LibTestContext context, LibTestSteps steps, CurlLibrary library, Action<CurlMime>? handleCreated = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(library);
        var check = new LibTestAssertions(context.StandardError);
        CurlMime root = library.MimeInit();
        handleCreated?.Invoke(root);
        CurlMime current = root;
        for (int level = 0; level < Levels; level++)
        {
            CurlMimePart part = current.AddPart();
            CurlMime sub = library.MimeInit();
            handleCreated?.Invoke(sub);
            _ = check.FailUnless(part.SetSubParts(sub) == CurlCode.Ok, "curl_mime_subparts failed", "result == CURLE_OK");
            current = sub;
        }

        root.Dispose();
        steps.Result = check.FailuresAsResult;
        return ValueTask.CompletedTask;
    }
}
