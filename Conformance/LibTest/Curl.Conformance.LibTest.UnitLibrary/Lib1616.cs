using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Options;
using Curl.Api.Options.Authentication;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib1616.c</c>: one handle through a Digest-authenticating proxy (<c>libtest_arg2</c>:<c>libtest_arg3</c>, which
/// <c>NOPROXY</c> excludes <c>libtest_arg2</c> from), five performs in a row: the case's URL, the excluded host
/// directly, the case's URL again, the same case number through a <c>CONNECT</c> tunnel to
/// <c>test.remote.example.com</c>, and the case's URL without the tunnel. A 407 from the host that is not the
/// proxy must leave no proxy Digest state behind. A failing step ends the program with its code; fewer than
/// four arguments end it with <see cref="LibTestErrorCodes.MajorBad"/> before anything is initialized.
/// </summary>
public sealed class Lib1616 : ILibTest
{
    /// <inheritdoc/>
    public string ProgramName => "lib1616";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Arguments.Count < 4
            ? Task.FromResult(LibTestResult.FromCurlCode(LibTestErrorCodes.MajorBad))
            : LibTestRun.WithMacroLibraryAsync(context, (steps, library) => TestAsync(context, steps, library, cancellationToken));
    }

    /// <summary>The program's body after <c>res_global_init</c>.</summary>
    /// <param name="context">The program's context, with at least four arguments.</param>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="library">The initialized library.</param>
    /// <param name="cancellationToken">Stops the transfers.</param>
    /// <returns>A task that completes when the program reaches <c>curl_global_cleanup</c>.</returns>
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
            string? host = context.Argument2;
            string? port = context.Argument3;
            string? caseNumber = context.Argument4;
            string direct = $"http://{host}:{port}/{caseNumber}0002";
            string tunneled = $"http://test.remote.example.com:{port}/{caseNumber}0004";

            (CurlOption Option, object? Value)[][] performs =
            [
                [(CurlOption.Proxy, $"http://{host}:{port}"), (CurlOption.Noproxy, host), (CurlOption.Proxyauth, (long)HttpAuthenticationMethods.Digest), (CurlOption.Proxyuserpwd, "silly:person"), (CurlOption.Url, context.Url)],
                [(CurlOption.Url, direct)],
                [(CurlOption.Url, context.Url)],
                [(CurlOption.Httpproxytunnel, 1L), (CurlOption.Url, tunneled)],
                [(CurlOption.Httpproxytunnel, 0L), (CurlOption.Url, context.Url)],
            ];
            foreach ((CurlOption Option, object? Value)[] options in performs)
            {
                if (!await PerformAsync(context, steps, easy, options, cancellationToken).ConfigureAwait(false))
                {
                    return;
                }
            }
        }
    }

    private static ValueTask<bool> PerformAsync(LibTestContext context, LibTestSteps steps, CurlEasy easy, (CurlOption Option, object? Value)[] options, CancellationToken cancellationToken) =>
        steps.SetOptionsAndPerformAsync(easy, [(CurlOption.Writedata, context.StandardOutput), .. options], cancellationToken);
}
