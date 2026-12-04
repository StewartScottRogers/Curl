using Curl.Api.Callbacks;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Info;
using Libcurl.Misc.Version;
using Libcurl.Options;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib1587.c</c>: where the library lists <c>SSLS-EXPORT</c> (<c>USE_OPENSSL</c>, the OpenSSL build Curl matches off
/// Windows), one verbose transfer of the URL with certificate and host checks off, whose write callback, on its first
/// call only, reads <c>CURLINFO_TLS_SESSION</c> and <c>CURLINFO_TLS_SSL_PTR</c> and, for each that answers
/// <c>CURLE_OK</c> with the OpenSSL backend, writes <see cref="SessionLine"/> or <see cref="SslPtrLine"/> on stdout
/// (upstream first reads and sets the OpenSSL options on the native pointer, which Curl's managed TLS does not have).
/// The program ends with the transfer's code. Where the library lists no <c>SSLS-EXPORT</c> (the Schannel build Curl
/// matches on Windows), the program is upstream's build without OpenSSL: it succeeds at once.
/// </summary>
public sealed class Lib1587 : ILibTest
{
    /// <summary>What the callback writes for <c>CURLINFO_TLS_SESSION</c>.</summary>
    public const string SessionLine = "CURLINFO_TLS_SESSION: OK\n";

    /// <summary>What the callback writes for <c>CURLINFO_TLS_SSL_PTR</c>.</summary>
    public const string SslPtrLine = "CURLINFO_TLS_SSL_PTR: OK\n";

    private const long OpenSslBackend = 1;

    /// <inheritdoc/>
    public string ProgramName => "lib1587";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        return LibTestRun.WithLibraryAsync(context, async (steps, library) =>
        {
            if (CurlVersion.Info(library).FeatureNames.Contains("SSLS-EXPORT"))
            {
                await TestAsync(context, steps, library, cancellationToken).ConfigureAwait(false);
            }
        });
    }

    /// <summary>The program's body as built with <c>USE_OPENSSL</c>, after <c>curl_global_init</c>.</summary>
    /// <param name="context">The program's context.</param>
    /// <param name="steps">The program's steps; <see cref="LibTestSteps.Result"/> becomes the program's <c>result</c>.</param>
    /// <param name="library">The initialized library.</param>
    /// <param name="cancellationToken">Stops the transfer.</param>
    /// <returns>A task that completes when the transfer ends.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static async ValueTask TestAsync(LibTestContext context, LibTestSteps steps, CurlLibrary library, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(library);
        CurlEasy? easy = library.IsCleanedUp ? null : library.EasyInit();
        if (easy is null)
        {
            return;
        }

        await using (easy.ConfigureAwait(false))
        {
            using StreamWriter output = LibTestRun.StandardOutputWriter(context);
            bool once = false;
            _ = easy.SetOption(CurlOption.Url, context.Url);
            _ = easy.SetOption(CurlOption.Writefunction, (WriteCallback)(data =>
            {
                if (!once)
                {
                    once = true;
                    WriteOkLines(easy, output);
                }

                return data.Length;
            }));
            _ = easy.SetOption(CurlOption.Verbose, 1L);
            _ = easy.SetOption(CurlOption.SslVerifypeer, 0L);
            _ = easy.SetOption(CurlOption.SslVerifyhost, 0L);
            steps.Result = await easy.PerformAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    // One line per info that answers CURLE_OK with the OpenSSL backend, as the OpenSSL build's calls on the SSL pointer succeed only then.
    private static void WriteOkLines(CurlEasy easy, StreamWriter output)
    {
        if (HasOpenSslBackend(easy, CurlInfo.TlsSession))
        {
            output.Write(SessionLine);
        }

        if (HasOpenSslBackend(easy, CurlInfo.TlsSslPtr))
        {
            output.Write(SslPtrLine);
        }
    }

    // CURLINFO_TLS_SESSION and CURLINFO_TLS_SSL_PTR always answer CURLE_OK with a session info on a live handle, so upstream's result check has no case left.
    private static bool HasOpenSslBackend(CurlEasy easy, CurlInfo info)
    {
        _ = easy.GetInfo(info, out CurlTlsSessionInfo? session);
        return session!.Backend == OpenSslBackend;
    }
}
