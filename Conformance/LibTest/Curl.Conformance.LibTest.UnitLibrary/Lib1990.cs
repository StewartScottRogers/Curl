using System.Globalization;
using Curl.Api.Codes;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Info;
using Libcurl.Options;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib1990.c</c> (case 1990, curl 8.24.0): the effective URL of a handle with no URL yet, then of one whose URL
/// <c>http://user:secret@[invalid/</c> is invalid. It writes <c>getinfo: N, url: 'URL'</c> (or <c>url: (NULL)</c> when
/// <c>CURLINFO_EFFECTIVE_URL</c> gave no string, as when the code is not <see cref="CurlCode.Ok"/>) for each, and
/// <c>perform: N</c> between them; an invalid URL with credentials must not be returned. The program ends with
/// <see cref="CurlCode.Ok"/>, or <see cref="LibTestErrorCodes.EasyInit"/> when the handle cannot be made.
/// </summary>
public sealed class Lib1990 : ILibTest
{
    /// <summary>The URL the program performs, which no URL parser accepts.</summary>
    public const string InvalidUrl = "http://user:secret@[invalid/";

    /// <inheritdoc/>
    public string ProgramName => "lib1990";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken) =>
        LibTestRun.WithLibraryAsync(context, (steps, library) => TestAsync(context, steps, library, cancellationToken));

    /// <summary>The program's body after <c>curl_global_init</c>.</summary>
    /// <param name="context">The program's context.</param>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="library">The initialized library.</param>
    /// <param name="cancellationToken">Stops the transfer.</param>
    /// <returns>A task that completes when the program reaches <c>curl_global_cleanup</c>.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static async ValueTask TestAsync(LibTestContext context, LibTestSteps steps, CurlLibrary library, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(library);
        CurlEasy? easy = library.IsCleanedUp ? null : library.EasyInit();
        if (easy is null)
        {
            steps.Result = LibTestErrorCodes.EasyInit;
            return;
        }

        await using (easy.ConfigureAwait(false))
        {
            using StreamWriter output = LibTestRun.StandardOutputWriter(context);
            ShowEffectiveUrl(easy, output);
            _ = easy.SetOption(CurlOption.Url, InvalidUrl);
            CurlCode performed = await easy.PerformAsync(cancellationToken).ConfigureAwait(false);
            output.Write(string.Create(CultureInfo.InvariantCulture, $"perform: {(int)performed}\n"));
            ShowEffectiveUrl(easy, output);
        }
    }

    private static void ShowEffectiveUrl(CurlEasy easy, StreamWriter output)
    {
        CurlCode result = easy.GetInfo(CurlInfo.EffectiveUrl, out object? value);
        string url = value is string text ? $"'{text}'" : "(NULL)";
        output.Write(string.Create(CultureInfo.InvariantCulture, $"getinfo: {(int)result}, url: {url}\n"));
    }
}
