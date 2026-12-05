using Libcurl.Global;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>cli_ev_download.c</c> (curl 8.23.0), the event-based download client case 2330 runs: serial transfers of one
/// URL with <c>CURLOPT_FORBID_REUSE</c>, driven only by <c>curl_multi_socket_action</c> (<see cref="CliEvDownloadRun"/>).
/// It answers the last transfer's <c>CURLcode</c>, 1 for a failure of its own, 2 for <c>-h</c> and a wrong number of
/// URLs, and 3 when the library does not start (<c>curl_global_init() failed</c>, <c>curl_multi_init() failed</c>).
/// <c>curl_global_trace("ids,time")</c> is left out: the managed library's verbose lines carry no trace prefix.
/// </summary>
/// <param name="timeProvider">The program's clock, for the timer, the response wait and the time limits.</param>
public sealed class CliEvDownload(TimeProvider timeProvider) : ILibTest
{
    private readonly TimeProvider timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    /// <inheritdoc/>
    public string ProgramName => "cli_ev_download";

    /// <inheritdoc/>
    public async Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        CliEvDownloadArguments? arguments = CliEvDownloadArguments.Parse(context.Arguments, context.StandardError, out int exitCode);
        if (arguments is null)
        {
            return new LibTestResult(exitCode);
        }

        if (context.Engine is null)
        {
            context.StandardError.Write("curl_global_init() failed\n");
            return new LibTestResult(3);
        }

        CurlLibrary library = CurlGlobal.Init(context.Engine, CurlGlobalFlags.All);
        await using (library.ConfigureAwait(false))
        {
            return new LibTestResult(await new CliEvDownloadRun(context, timeProvider, arguments).TestAsync(library, cancellationToken).ConfigureAwait(false));
        }
    }
}
