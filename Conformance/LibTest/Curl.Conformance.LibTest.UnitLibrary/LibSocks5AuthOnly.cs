using Curl.Api.Codes;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Options;

namespace Curl.Conformance.LibTest;

/// <summary>
/// What <c>lib1742.c</c>, <c>lib1744.c</c> and <c>lib1745.c</c> share: the SOCKS5 proxy <c>libtest_arg2</c> with the
/// user <c>silly:person</c> set on a handle, the <c>CURLAUTH_BASIC | CURLAUTH_ONLY</c> value they offer, and the
/// two-argument check that opens each program. Fewer than two arguments end the program with
/// <see cref="LibTestErrorCodes.MajorBad"/> before anything is initialised.
/// </summary>
public static class LibSocks5AuthOnly
{
    /// <summary><c>CURLAUTH_ONLY</c>, <c>(unsigned long)1 &lt;&lt; 31</c>, as <c>(long)CURLAUTH_ONLY</c> passes it.</summary>
    public const long AuthOnly = 1L << 31;

    /// <summary><c>CURLAUTH_BASIC</c>, the user name and password method.</summary>
    public const long AuthBasic = 1;

    /// <summary><c>CURLPROXY_SOCKS5</c>.</summary>
    public const long ProxySocks5 = 5;

    /// <summary>The proxy user and password every program sets.</summary>
    public const string ProxyUserAndPassword = "silly:person";

    /// <summary>The program's <c>if(test_argc &lt; 2) return TEST_ERR_MAJOR_BAD;</c> answer for a context with too few arguments.</summary>
    /// <param name="context">The program's context.</param>
    /// <returns>The answer, or <see langword="null"/> when the program goes on.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    public static LibTestResult? TooFewArguments(LibTestContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Arguments.Count < 2 ? LibTestResult.FromCurlCode(LibTestErrorCodes.MajorBad) : null;
    }

    /// <summary>The write target, URL, proxy, proxy type and proxy user options the three programs set first, in their order.</summary>
    /// <param name="context">The program's context.</param>
    /// <returns>The options and their values.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    public static IReadOnlyList<(CurlOption Option, object? Value)> ProxyOptions(LibTestContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return
        [
            (CurlOption.Writedata, context.StandardOutput),
            (CurlOption.Url, context.Url),
            (CurlOption.Proxy, context.Argument2),
            (CurlOption.Proxytype, ProxySocks5),
            (CurlOption.Proxyuserpwd, ProxyUserAndPassword),
        ];
    }

    /// <summary>
    /// The shared body of lib1744 and lib1745: <paramref name="firstOptions"/> after <see cref="ProxyOptions"/>, a
    /// transfer, then, when it succeeded, <c>CURLOPT_SOCKS5_AUTH</c> of <c>CURLAUTH_BASIC | CURLAUTH_ONLY</c> and a
    /// second transfer on the same handle.
    /// </summary>
    /// <param name="context">The program's context.</param>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="library">The initialized library.</param>
    /// <param name="firstOptions">The options set after <see cref="ProxyOptions"/> and before the first transfer.</param>
    /// <param name="cancellationToken">Stops the transfers.</param>
    /// <returns>A task that completes when the program reaches <c>curl_global_cleanup</c>.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static async ValueTask TwoTransfersAsync(
        LibTestContext context,
        LibTestSteps steps,
        CurlLibrary library,
        IEnumerable<(CurlOption Option, object? Value)> firstOptions,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(firstOptions);
        if (!steps.EasyInitOrMajorBad(library, out CurlEasy? easy))
        {
            return;
        }

        await using (easy.ConfigureAwait(false))
        {
            if (steps.EasySetOptions(easy, [.. ProxyOptions(context), .. firstOptions])
                && await steps.EasyPerformAsync(easy, cancellationToken).ConfigureAwait(false)
                && steps.EasySetOption(easy, CurlOption.Socks5Auth, AuthBasic | AuthOnly))
            {
                _ = await steps.EasyPerformAsync(easy, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary><c>CURLE_BAD_FUNCTION_ARGUMENT</c>, what <c>CURLAUTH_ONLY</c> alone must answer.</summary>
    public const CurlCode RefusedWithoutAMethod = CurlCode.BadFunctionArgument;
}
