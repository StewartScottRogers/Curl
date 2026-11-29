using Curl.Cli;
using Curl.Core.Multipart;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// Opening the --trace output once, after upload and form file sizes are read.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Opens the run's <see cref="transferEventOutput" /> over a new <see cref="eventStandardError" /> the
    /// first time a URL is about to transfer, and does nothing after that.
    /// </summary>
    /// <param name="options">The option group whose <c>-v</c> and trace options the output follows.</param>
    /// <returns>A task that completes when the output is open.</returns>
    private async Task OpenTransferEventOutputOnceAsync(CommandLineOptions options)
    {
        if (eventStandardError is not null)
        {
            return;
        }

        eventStandardError = new HoldableStream(standardError);
        transferEventOutput = await TransferEventOutput
            .OpenAsync(options, fileSystem, GatedDeferringStandardOutput, eventStandardError, runsOnWindows, standardOutputIsTerminal, timeProvider, () => standardOutputSwitchedToBinary, standardErrorIsStandardOutput)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Sizes the first URL's <c>-T</c> file, taken as written, before the run's trace file opens and
    /// truncates it, keeping the size as <see cref="uploadSizedBeforeTrace" />: curl 8.22.0 sizes the upload
    /// before its first trace event opens the <c>--trace</c> file, so when both name one file it still
    /// expects the bytes the file held (AF-0513, ADR-1175). Does nothing once the event output is open,
    /// without a trace file, or for a URL with no <c>-T</c> file or one uploading standard input.
    /// </summary>
    /// <param name="options">The option group.</param>
    /// <param name="index">The URL's position in the group.</param>
    /// <returns>A task that completes when the file is sized.</returns>
    private async Task SizeUploadBeforeTraceFileOpensAsync(CommandLineOptions options, int index)
    {
        if (eventStandardError is not null || options.TraceFile is null
            || UploadFileOf(options, index) is not { } uploadFile || UploadUrl.IsStandardInput(uploadFile))
        {
            return;
        }

        FileOpenResult opened = await fileSystem.OpenForReadAsync(uploadFile, CancellationToken.None).ConfigureAwait(false);
        if (opened.Content is { } content)
        {
            await content.DisposeAsync().ConfigureAwait(false);
            uploadSizedBeforeTrace = (uploadFile, opened.Length);
        }
    }

    /// <summary>
    /// Sizes the <c>-F</c> file parts before the run's trace file opens and truncates one of them, handing the
    /// sizes to the form builder so a part whose file shrinks fails with exit 26 as curl 8.22.0's does (AF-0982).
    /// Does nothing once the event output is open or without a trace file.
    /// </summary>
    /// <param name="options">The option group.</param>
    /// <returns>A task that completes when the files are sized.</returns>
    private async Task SizeFormFilesBeforeTraceFileOpensAsync(CommandLineOptions options)
    {
        if (eventStandardError is not null || options.TraceFile is null
            || EasyOptionsFromCommandLine.HttpOf(options).MimePost is not { } mimePost)
        {
            return;
        }

        Dictionary<string, long> sizes = [];
        foreach (MultipartFormPart part in FormFileParts(MultipartFormPartMapping.FromMimeBody(mimePost)))
        {
            FileOpenResult opened = await fileSystem.OpenForReadAsync(part.Content, CancellationToken.None).ConfigureAwait(false);
            if (opened.Content is { } content)
            {
                await content.DisposeAsync().ConfigureAwait(false);
                sizes[part.Content] = opened.Length;
            }
        }

        formFileSizesBeforeTrace = sizes;
    }

    private static IEnumerable<MultipartFormPart> FormFileParts(IEnumerable<MultipartFormPart> parts) =>
        parts.SelectMany(part => part.Kind is MultipartFormPartKind.FileUpload or MultipartFormPartKind.FileContent
            ? (part.ReadsStandardInput ? [] : [part])
            : FormFileParts(part.Parts));

    /// <summary>
    /// Wraps an opened <c>-T</c> file in an <see cref="UploadSizedBeforeTraceStream" /> when
    /// <see cref="SizeUploadBeforeTraceFileOpensAsync" /> sized the same path larger than it is now.
    /// </summary>
    /// <param name="uploadFile">The <c>-T</c> file's path.</param>
    /// <param name="opened">The file's open.</param>
    /// <param name="upload">The opened file's stream.</param>
    /// <returns>The stream to upload and the size it reports.</returns>
    private (Stream Upload, long Length) UploadSizedAtOpen(string uploadFile, FileOpenResult opened, Stream upload) =>
        uploadSizedBeforeTrace is { } sized && sized.Path == uploadFile && sized.Length > opened.Length
            ? (new UploadSizedBeforeTraceStream(upload, sized.Length), sized.Length)
            : (upload, opened.Length);
}
