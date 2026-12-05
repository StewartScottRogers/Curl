using Curl.Api.Codes;
using Curl.Api.EngineContracts.Mime;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Mime;
using Libcurl.Options;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib2270.c</c>: a MIME post of one part <c>field</c>=<c>value</c> resumed from offset 1 must be refused with
/// <c>CURLE_BAD_FUNCTION_ARGUMENT</c>; then the same field as a <c>curl_formadd</c> form resumed from offset -1 must be
/// refused the same way. Any other answer writes <c>MIME resume returned N, expected N</c> (or <c>form resume ...</c>) to
/// standard error and ends the program with <see cref="LibTestErrorCodes.Failure"/>. The program starts with
/// <see cref="LibTestErrorCodes.MajorBad"/> as its result and ends with <c>CURLE_OK</c> only when both resumes were refused.
/// Libcurl's <c>curl_mime_init</c> and <c>curl_mime_addpart</c> cannot fail, so their <c>if(!...)</c> lines are left out, and so are the <c>easy_setopt</c> jumps: the options set here are ones a handle never refuses.
/// </summary>
#pragma warning disable CS0618 // curl_formadd is deprecated upstream too; lib2270 exercises it.
public sealed class Lib2270 : ILibTest
{
    /// <inheritdoc/>
    public string ProgramName => "lib2270";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken) =>
        LibTestRun.WithLibraryAsync(context, (steps, library) => TestAsync(context, steps, library, cancellationToken));

    /// <summary>The program's body after <c>curl_global_init</c>.</summary>
    /// <param name="context">The program's context.</param>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="library">The initialized library.</param>
    /// <param name="cancellationToken">Stops the transfers.</param>
    /// <returns>A task that completes when the program reaches <c>curl_global_cleanup</c>.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static async ValueTask TestAsync(LibTestContext context, LibTestSteps steps, CurlLibrary library, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(steps);
        steps.Result = LibTestErrorCodes.MajorBad;
        if (!steps.EasyInitOrMajorBad(library, out CurlEasy? easy))
        {
            return;
        }

        CurlForm? form = null;
        try
        {
            await using (easy.ConfigureAwait(false))
            {
                using CurlMime mime = library.MimeInit();
                if (await MimeResumeIsRefusedAsync(context, steps, easy, mime, cancellationToken).ConfigureAwait(false)
                    && AddForm(context, steps, library, ref form))
                {
                    _ = easy.SetOption(CurlOption.Mimepost, null);
                    _ = easy.SetOption(CurlOption.Httppost, form);
                    _ = easy.SetOption(CurlOption.ResumeFromLarge, -1L);
                    if (await ResumeIsRefusedAsync(context, steps, easy, "form", cancellationToken).ConfigureAwait(false))
                    {
                        steps.Result = CurlCode.Ok;
                    }
                }
            }
        }
        finally
        {
            CurlForm.Free(form);
        }
    }

    private static async ValueTask<bool> MimeResumeIsRefusedAsync(LibTestContext context, LibTestSteps steps, CurlEasy easy, CurlMime mime, CancellationToken cancellationToken)
    {
        CurlMimePart part = mime.AddPart();
        steps.Result = LibTestMimeCalls.FirstFailure([() => part.SetName("field"), () => part.SetData("value")], out _);
        if (steps.Result != CurlCode.Ok)
        {
            return false;
        }

        _ = easy.SetOption(CurlOption.Url, context.Url);
        _ = easy.SetOption(CurlOption.Mimepost, mime);
        _ = easy.SetOption(CurlOption.ResumeFromLarge, 1L);
        return await ResumeIsRefusedAsync(context, steps, easy, "MIME", cancellationToken).ConfigureAwait(false);
    }
    private static bool AddForm(LibTestContext context, LibTestSteps steps, CurlLibrary library, ref CurlForm? form)
    {
        CurlFormAddCode code = CurlForm.Add(library, ref form, new CurlFormArgument(CurlFormOption.CopyName, "field"), new CurlFormArgument(CurlFormOption.CopyContents, "value"));
        if (code == CurlFormAddCode.Ok)
        {
            return true;
        }

        context.StandardError.Write($"curl_formadd() failed with code {(int)code}\n");
        steps.Result = LibTestErrorCodes.Failure;
        return false;
    }

    private static async ValueTask<bool> ResumeIsRefusedAsync(LibTestContext context, LibTestSteps steps, CurlEasy easy, string kind, CancellationToken cancellationToken)
    {
        CurlCode answer = await easy.PerformAsync(cancellationToken).ConfigureAwait(false);
        if (answer == CurlCode.BadFunctionArgument)
        {
            return true;
        }

        context.StandardError.Write($"{kind} resume returned {(int)answer}, expected {(int)CurlCode.BadFunctionArgument}\n");
        steps.Result = LibTestErrorCodes.Failure;
        return false;
    }
}
