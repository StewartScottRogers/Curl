using Curl.Api.Codes;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Options;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib1742.c</c> (cases 1742 and 1743): <c>CURLOPT_SOCKS5_AUTH</c> of <c>CURLAUTH_ONLY</c> without a method must
/// answer <c>CURLE_BAD_FUNCTION_ARGUMENT</c>, else <c>CURLAUTH_ONLY without a method was accepted</c> goes to stderr
/// and the program ends with <see cref="LibTestErrorCodes.Failure"/>; then one verbose transfer through the SOCKS5
/// proxy <c>libtest_arg2</c> as <c>silly:person</c>, offering <c>CURLAUTH_BASIC | CURLAUTH_ONLY</c>. The transfer's
/// code is the program's. Fewer than two arguments answer <see cref="LibTestErrorCodes.MajorBad"/>.
/// </summary>
public sealed class Lib1742 : ILibTest
{
    /// <inheritdoc/>
    public string ProgramName => "lib1742";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        LibTestResult? tooFew = LibSocks5AuthOnly.TooFewArguments(context);
        return tooFew is { } answer
            ? Task.FromResult(answer)
            : LibTestRun.WithMacroLibraryAsync(context, (steps, library) => TestAsync(context, steps, library, SetOnlyWithoutAMethod, cancellationToken));
    }

    /// <summary>
    /// <c>if(curl_easy_setopt(curl, CURLOPT_SOCKS5_AUTH, (long)CURLAUTH_ONLY) != CURLE_BAD_FUNCTION_ARGUMENT)</c>:
    /// any other answer writes <c>CURLAUTH_ONLY without a method was accepted</c> on stderr and sets
    /// <see cref="LibTestSteps.Result"/> to <see cref="LibTestErrorCodes.Failure"/>.
    /// </summary>
    /// <param name="context">The program's context.</param>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="answer">What <c>curl_easy_setopt</c> answered.</param>
    /// <returns>Whether the program goes on.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static bool CheckRefusal(LibTestContext context, LibTestSteps steps, CurlCode answer)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(steps);
        if (answer == LibSocks5AuthOnly.RefusedWithoutAMethod)
        {
            return true;
        }

        context.StandardError.Write("CURLAUTH_ONLY without a method was accepted\n");
        steps.Result = LibTestErrorCodes.Failure;
        return false;
    }

    /// <summary><c>curl_easy_setopt(curl, CURLOPT_SOCKS5_AUTH, (long)CURLAUTH_ONLY)</c>.</summary>
    /// <param name="easy">The handle.</param>
    /// <returns>The code the option setter answers.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="easy"/> is <see langword="null"/>.</exception>
    public static CurlCode SetOnlyWithoutAMethod(CurlEasy easy)
    {
        ArgumentNullException.ThrowIfNull(easy);
        return easy.SetOption(CurlOption.Socks5Auth, LibSocks5AuthOnly.AuthOnly);
    }

    /// <summary>The program's body after <c>global_init</c>.</summary>
    /// <param name="context">The program's context.</param>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="library">The initialized library.</param>
    /// <param name="setOnlyWithoutAMethod">Sets <c>CURLOPT_SOCKS5_AUTH</c> to <c>CURLAUTH_ONLY</c> alone and answers the code; <see cref="SetOnlyWithoutAMethod"/> for the program.</param>
    /// <param name="cancellationToken">Stops the transfer.</param>
    /// <returns>A task that completes when the program reaches <c>curl_global_cleanup</c>.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static async ValueTask TestAsync(
        LibTestContext context,
        LibTestSteps steps,
        CurlLibrary library,
        Func<CurlEasy, CurlCode> setOnlyWithoutAMethod,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(steps);
        if (!steps.EasyInitOrMajorBad(library, out CurlEasy? easy))
        {
            return;
        }

        await using (easy.ConfigureAwait(false))
        {
            if (!CheckRefusal(context, steps, setOnlyWithoutAMethod(easy)))
            {
                return;
            }

            _ = await steps.SetOptionsAndPerformAsync(
                easy,
                [
                    .. LibSocks5AuthOnly.ProxyOptions(context),
                    (CurlOption.Socks5Auth, LibSocks5AuthOnly.AuthBasic | LibSocks5AuthOnly.AuthOnly),
                    (CurlOption.Verbose, 1L),
                ],
                cancellationToken).ConfigureAwait(false);
        }
    }
}
