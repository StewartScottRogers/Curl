using Libcurl.Global;
using Libcurl.Options;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib1744.c</c>: a verbose transfer through the SOCKS5 proxy <c>libtest_arg2</c> as <c>silly:person</c>, then,
/// when it succeeded, the same handle offering <c>CURLAUTH_BASIC | CURLAUTH_ONLY</c> for a second transfer, which
/// must not reuse the first one's unauthenticated connection. The last transfer's code is the program's. Fewer than
/// two arguments answer <see cref="LibTestErrorCodes.MajorBad"/>.
/// </summary>
public sealed class Lib1744 : ILibTest
{
    /// <inheritdoc/>
    public string ProgramName => "lib1744";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        LibTestResult? tooFew = LibSocks5AuthOnly.TooFewArguments(context);
        return tooFew is { } answer
            ? Task.FromResult(answer)
            : LibTestRun.WithMacroLibraryAsync(context, (steps, library) => TestAsync(context, steps, library, cancellationToken));
    }

    /// <summary>The program's body after <c>global_init</c>.</summary>
    /// <param name="context">The program's context.</param>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="library">The initialized library.</param>
    /// <param name="cancellationToken">Stops the transfers.</param>
    /// <returns>A task that completes when the program reaches <c>curl_global_cleanup</c>.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static ValueTask TestAsync(LibTestContext context, LibTestSteps steps, CurlLibrary library, CancellationToken cancellationToken) =>
        LibSocks5AuthOnly.TwoTransfersAsync(context, steps, library, [(CurlOption.Verbose, 1L)], cancellationToken);
}
