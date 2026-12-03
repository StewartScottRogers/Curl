using Curl.Api.Options.Protocols;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Misc.DatesAndLists;
using Libcurl.Options;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib3233.c</c>: an RTSP <c>OPTIONS</c> of the case's URL, verbose, with the headers and body going to stdout,
/// following redirects to <c>rtsp</c> only, and <c>CURLOPT_RESOLVE</c> holding <c>libtest_arg2</c>. The perform's code is
/// the program's; the checks of <c>curl_slist_append</c> and <c>easy_setopt</c>, which cannot fail here, are left out.
/// </summary>
public sealed class Lib3233 : ILibTest
{
    /// <inheritdoc/>
    public string ProgramName => "lib3233";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        return LibTestRun.WithLibraryAsync(context, (steps, library) => TestAsync(context, steps, library, cancellationToken));
    }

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

        CurlSlist resolve = CurlSlist.Append(null, context.Argument2 ?? string.Empty);
        await using (easy.ConfigureAwait(false))
        {
            _ = await steps.SetOptionsAndPerformAsync(
                easy,
                [
                    (CurlOption.Headerdata, context.StandardOutput),
                    (CurlOption.Writedata, context.StandardOutput),
                    (CurlOption.Verbose, 1L),
                    (CurlOption.Url, context.Url),
                    (CurlOption.RtspStreamUri, context.Url),
                    (CurlOption.RtspRequest, (long)RtspRequest.Options),
                    (CurlOption.Followlocation, 1L),
                    (CurlOption.RedirProtocolsStr, "rtsp"),
                    (CurlOption.Resolve, resolve),
                ],
                cancellationToken).ConfigureAwait(false);
        }

        CurlSlist.FreeAll(resolve);
    }
}
