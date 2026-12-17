using Curl.Api.Codes;
using Curl.Api.Options.Http;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Options;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib1923.c</c> (case 1923, curl 8.24.0): a handle whose HSTS cache file is the program's URL argument, enabled
/// and read only (<c>CURLHSTS_ENABLE | CURLHSTS_READONLYFILE</c>), and a <c>curl_easy_duphandle</c> copy of it; both
/// are cleaned up, and neither may rewrite the user-managed file. The program ends with <see cref="CurlCode.Ok"/>.
/// Libcurl takes these two values without fail and its <c>curl_easy_duphandle</c> does not return null, so the
/// <c>easy_setopt</c> macros' jumps to <c>test_cleanup</c> and the out-of-memory check are left out.
/// </summary>
public sealed class Lib1923 : ILibTest
{
    /// <inheritdoc/>
    public string ProgramName => "lib1923";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        return LibTestRun.WithMacroLibraryAsync(context, (steps, library) => TestAsync(context, steps, library));
    }

    /// <summary>The program's body after <c>global_init</c>.</summary>
    /// <param name="context">The program's context.</param>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="library">The initialized library.</param>
    /// <returns>A task that completes when the program reaches <c>curl_global_cleanup</c>.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static async ValueTask TestAsync(LibTestContext context, LibTestSteps steps, CurlLibrary library)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(steps);
        if (!steps.EasyInit(library, out CurlEasy? easy))
        {
            return;
        }

        await using (easy.ConfigureAwait(false))
        {
            LibTestRun.SetOptionsUnchecked(easy, [(CurlOption.Hsts, context.Url), (CurlOption.HstsCtrl, (long)(HstsControl.Enable | HstsControl.ReadOnlyFile))]);
            await using CurlEasy duplicate = easy.DupHandle();
        }
    }
}
