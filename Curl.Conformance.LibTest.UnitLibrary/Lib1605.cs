using Curl.Api.Codes;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Misc.Strings;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib1605.c</c> (a unit check built as a libtest, curl 8.23.0): <c>curl_easy_escape</c> and <c>curl_easy_unescape</c>
/// given a negative length must answer <c>NULL</c>. Each answer that is not <c>NULL</c> writes upstream's
/// <c>fail_unless</c> line to standard error and adds one to the program's result, as <c>unitcheck.h</c> does.
/// </summary>
public sealed class Lib1605 : ILibTest
{
    /// <inheritdoc/>
    public string ProgramName => "lib1605";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken) =>
        LibTestRun.WithMacroLibraryAsync(context, (steps, library) => TestAsync(context, steps, library));

    /// <summary>The program's body after <c>global_init</c>.</summary>
    /// <param name="context">The program's context.</param>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="library">The initialized library.</param>
    /// <returns>A completed task: the program makes no transfer.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static ValueTask TestAsync(LibTestContext context, LibTestSteps steps, CurlLibrary library)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(steps);
        if (!steps.EasyInitOrMajorBad(library, out CurlEasy? easy))
        {
            return ValueTask.CompletedTask;
        }

        int failures = CountIfAnswered(context, 43, CurlStrings.Escape(easy, string.Empty, -1))
            + CountIfAnswered(context, 46, CurlStrings.Unescape(easy, "%41%41%41%41", -1, out _));
        steps.Result = (CurlCode)failures;
        return easy.DisposeAsync();
    }

    /// <summary>upstream's <c>fail_unless(!esc, "negative string length cannot work")</c>.</summary>
    /// <param name="context">The program's context.</param>
    /// <param name="line">The source line the check is on, as <c>unitcheck.h</c> prints it.</param>
    /// <param name="answer">What the call answered; it must be <see langword="null"/>.</param>
    /// <returns>1 and the failure line on standard error when <paramref name="answer"/> is not <see langword="null"/>, else 0.</returns>
    public static int CountIfAnswered(LibTestContext context, int line, object? answer)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (answer is null)
        {
            return 0;
        }

        context.StandardError.Write($"lib1605.c:{line} Assertion '!esc' FAILED: negative string length cannot work\n");
        return 1;
    }
}
