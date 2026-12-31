using Curl.Cli;
using Curl.Core.Globbing;
using Curl.Protocol.Abstractions;
using Libcurl.Misc.ErrorText;

namespace Curl.Console;

// What a run still writes when -C beside a request body is refused.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Creates the first <c>-o</c> file, empty and for appending, when the refusal is a <c>-C</c> offset
    /// beside a request body: curl 8.22.0 opens a resumed transfer's output file before it meets that
    /// check at transfer setup, so it leaves the file behind with exit 2 (CGR-240, BL-3769). A file that
    /// cannot be created is passed over.
    /// </summary>
    /// <param name="refusal">The refusal.</param>
    /// <param name="optionsRead">The options read before the refusal.</param>
    /// <returns>A task that completes when the file is created or passed over.</returns>
    private async Task CreateOutputFileOfContinueAtRefusalAsync(CommandLineRefusal refusal, CommandLineOptions optionsRead)
    {
        if (OutputFileOfContinueAtRefusal(refusal, optionsRead) is not { } path)
        {
            return;
        }

        FileOpenResult opened = await fileSystem
            .OpenForWriteAsync(path, FileWriteMode.Append, DeferredOutputFileStream.CreateMode, CancellationToken.None)
            .ConfigureAwait(false);
        if (opened.Content is { } created)
        {
            await created.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Renders the <c>-w</c> template for a <c>-C</c> offset refused beside a request body, as curl does for a
    /// transfer that fails at setup: the first URL's transfer failed with the refusal's exit code (BL-5119), its
    /// <c>%{method}</c> <c>GET</c> (BL-7205).
    /// </summary>
    /// <param name="refusal">The refusal.</param>
    /// <param name="optionsRead">The options read before the refusal.</param>
    /// <returns>A task that completes when the template, if any, is written.</returns>
    private async Task WriteOutOfContinueAtRefusalAsync(CommandLineRefusal refusal, CommandLineOptions optionsRead)
    {
        if (!refusal.FoundAtTransferSetup || !ResumesBesideRequestBody(optionsRead) || optionsRead.WriteOut is null)
        {
            return;
        }

        UrlGlobMatch match = UrlGlob.Unglobbed(optionsRead.Urls[0]).Expand().First();
        _ = UrlTransfer.TryCreate(optionsRead, 0, 0, transferPerformer.TakeTransferId(), match, null, runsOnWindows, out UrlTransfer? transfer, out _);
        runningTransfer.Value = NewRunningTransferState(CancellationToken.None, deferringStandardOutput, GatedDeferringStandardOutput);
        Running.RefusedBeforeItsMethodWasSet = true;
        // curl prints conn_id -1 and xfer_id -1 for it (curl 8.24.0, BL-7687).
        Running.RefusedAtSetUp = true;
        TransferResult result = TransferResult.Failure(refusal.ExitCode, CurlEasyErrorText.Of(refusal.ExitCode));
        bool standardOutputIsBinary = DumpsHeadersToStandardOutput(optionsRead) || (!optionsRead.UseAscii && !WritesToFile(optionsRead, 0));
        await WriteOutAsync(optionsRead, transfer!, match.Url, match.Url, result, standardOutputIsBinary).ConfigureAwait(false);
    }

    /// <summary>Whether <paramref name="options" /> has a <c>-C</c> offset past zero and a request body: a <c>-F</c> form or a <c>-d</c> body not moved into the query by <c>-G</c>.</summary>
    private static bool ResumesBesideRequestBody(CommandLineOptions options) =>
        options.ResumeFrom > 0
        && (options.HttpMethodSelected == SelectedHttpMethod.MultipartFormPost || (options.PostData is not null && !options.DataInQuery))
        && options.Urls.Count > 0;

    /// <summary>The file <see cref="CreateOutputFileOfContinueAtRefusalAsync" /> creates, or <see langword="null" /> for none.</summary>
    private static string? OutputFileOfContinueAtRefusal(CommandLineRefusal refusal, CommandLineOptions optionsRead) =>
        refusal.FoundAtTransferSetup && ResumesBesideRequestBody(optionsRead)
        && optionsRead.UrlOutputs[0].FileName is { } fileName && fileName != UrlTransfer.StandardOutputFileName
            ? InOutputDirectory(optionsRead, fileName)
            : null;
}
