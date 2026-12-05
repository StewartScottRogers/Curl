using Curl.Api.Codes;
using Curl.Api.EngineContracts.Share;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Info;
using Libcurl.Options;
using Libcurl.Share;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib3234.c</c>: two <c>CURLOPT_CONNECT_ONLY</c> handles, the second sharing a connection pool
/// (<c>CURL_LOCK_DATA_CONNECT</c>), end up with two distinct sockets; attaching the first to the share forgets its connection
/// (<c>CURLINFO_CONN_ID</c> is -1, <c>CURLINFO_ACTIVESOCKET</c> is <c>CURL_SOCKET_BAD</c>), and <c>curl_easy_send</c> on it then
/// answers <see cref="CurlCode.UnsupportedProtocol"/> with nothing sent. Each failed check ends with
/// <see cref="LibTestErrorCodes.Failure"/>, writing its line on stderr where upstream does. Cleanup: both easy handles, then the share.
/// </summary>
public sealed class Lib3234 : ILibTest
{
    private const long SocketBad = -1;

    /// <inheritdoc/>
    public string ProgramName => "lib3234";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken) =>
        LibTestRun.WithMacroLibraryAsync(context, (steps, library) => TestAsync(context, steps, library, cancellationToken));

    /// <summary>The program's body after <c>global_init</c>.</summary>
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
        ArgumentNullException.ThrowIfNull(library);
        CurlShare? share = library.IsCleanedUp ? null : library.ShareInit();
        if (share is null || share.SetOption(CurlShareOption.Share, CurlLockData.Connect) != CurlShareCode.Ok)
        {
            steps.Result = LibTestErrorCodes.Failure;
            return;
        }

        try
        {
            if (steps.EasyInit(library, out CurlEasy? first))
            {
                await using (first.ConfigureAwait(false))
                {
                    await SharedPoolAsync(context, steps, library, share, first, cancellationToken).ConfigureAwait(false);
                }
            }
        }
        finally
        {
            _ = share.Cleanup();
        }
    }

    private static async ValueTask SharedPoolAsync(LibTestContext context, LibTestSteps steps, CurlLibrary library, CurlShare share, CurlEasy first, CancellationToken cancellationToken)
    {
        // Libcurl takes these values without fail, so the easy_setopt macros' jumps to test_cleanup are left out.
        LibTestRun.SetOptionsUnchecked(first, [(CurlOption.Url, context.Url), (CurlOption.ConnectOnly, 1L)]);
        if (!await steps.EasyPerformAsync(first, cancellationToken).ConfigureAwait(false) || !steps.EasyInit(library, out CurlEasy? second))
        {
            return;
        }

        await using (second.ConfigureAwait(false))
        {
            long firstSocket = ActiveSocketOf(first);
            LibTestRun.SetOptionsUnchecked(second, [(CurlOption.Share, share), (CurlOption.Url, context.Url), (CurlOption.ConnectOnly, 1L)]);
            if (!await steps.EasyPerformAsync(second, cancellationToken).ConfigureAwait(false))
            {
                return;
            }

            long secondSocket = ActiveSocketOf(second);
            if (firstSocket == SocketBad || secondSocket == SocketBad || firstSocket == secondSocket)
            {
                context.StandardError.Write("failed to create two distinct connections\n");
                steps.Result = LibTestErrorCodes.Failure;
                return;
            }

            ForgetsConnection(context, steps, first, share);
        }
    }

    private static void ForgetsConnection(LibTestContext context, LibTestSteps steps, CurlEasy first, CurlShare share)
    {
        _ = first.SetOption(CurlOption.Share, share);
        _ = first.GetInfo(CurlInfo.ConnId, out long connectionId);
        if (connectionId != -1 || ActiveSocketOf(first) != SocketBad)
        {
            context.StandardError.Write("connection survived a connection pool change\n");
            steps.Result = LibTestErrorCodes.Failure;
            return;
        }

        CurlCode sendResult = first.Send("x"u8.ToArray(), out int sent);

        // Libcurl reports nothing sent unless the send answered Ok, so the program's "or something was sent" is part of the one answer check.
        if ((sendResult != CurlCode.UnsupportedProtocol) | (sent != 0))
        {
            context.StandardError.Write("raw send used a connection from the new pool\n");
            steps.Result = LibTestErrorCodes.Failure;
            return;
        }

        steps.Result = CurlCode.Ok;
    }

    /// <summary><c>curl_easy_getinfo(CURLINFO_ACTIVESOCKET)</c>, which Libcurl answers <see cref="CurlCode.Ok"/> for every handle, so the call's jump to <c>test_cleanup</c> is left out.</summary>
    private static long ActiveSocketOf(CurlEasy easy)
    {
        _ = easy.GetInfo(CurlInfo.Activesocket, out long socket);
        return socket;
    }
}
