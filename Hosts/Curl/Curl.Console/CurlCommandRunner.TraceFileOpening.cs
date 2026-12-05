using System.Collections.Concurrent;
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
    /// The open of a <c>-T</c> file that cannot be sought, made before the run's trace file opened and kept for the
    /// transfer that uploads it, with its path; <see langword="null" /> when none was kept or it has been taken
    /// (<see cref="OpenUploadFileAsync" />).
    /// </summary>
    private (string Path, FileOpenResult Open)? uploadKeptFromTraceSizing;

    /// <summary>
    /// Sizes the first URL's <c>-T</c> file, taken as written, before the run's trace file opens and
    /// truncates it, keeping the size as <see cref="uploadSizedBeforeTrace" />: curl 8.22.0 sizes the upload
    /// before its first trace event opens the <c>--trace</c> file, so when both name one file it still
    /// expects the bytes the file held (AF-0513, ADR-1175). One that cannot be sought is not sized but kept open
    /// (<see cref="SizeAndCloseOrKeepUploadAsync" />). Does nothing once the event output is open,
    /// without a trace file, or for a URL with no <c>-T</c> file or one uploading standard input.
    /// </summary>
    /// <param name="options">The option group.</param>
    /// <param name="index">The URL's position in the group.</param>
    /// <returns>A task that completes when the file is sized or kept.</returns>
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
            await SizeAndCloseOrKeepUploadAsync(uploadFile, opened, content).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Sizes and closes a <c>-T</c> file that can be sought, as a regular file can: its transfer opens it again.
    /// One that cannot be sought, as a named pipe cannot, has no size and is kept open for the transfer, because
    /// a close would end its writer and a second open wait for another (BL-6178).
    /// </summary>
    /// <param name="uploadFile">The <c>-T</c> file's path.</param>
    /// <param name="opened">The successful open of the file.</param>
    /// <param name="content">The open file.</param>
    /// <returns>A task that completes when the file is closed or kept.</returns>
    private async Task SizeAndCloseOrKeepUploadAsync(string uploadFile, FileOpenResult opened, Stream content)
    {
        if (!content.CanSeek)
        {
            uploadKeptFromTraceSizing = (uploadFile, opened);
            return;
        }

        await content.DisposeAsync().ConfigureAwait(false);
        uploadSizedBeforeTrace = (uploadFile, opened.Length);
    }

    /// <summary>
    /// Takes the open of <paramref name="uploadFile" /> kept from <see cref="SizeUploadBeforeTraceFileOpensAsync" />,
    /// or opens the file when none of it was kept.
    /// </summary>
    /// <param name="uploadFile">The <c>-T</c> file's path.</param>
    /// <returns>The open, which may have failed, and whose file the caller closes or keeps.</returns>
    private async ValueTask<FileOpenResult> OpenUploadFileAsync(string uploadFile)
    {
        if (uploadKeptFromTraceSizing is { } kept && kept.Path == uploadFile)
        {
            uploadKeptFromTraceSizing = null;
            return kept.Open;
        }

        return await fileSystem.OpenForReadAsync(uploadFile, CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>
    /// Closes the <c>-T</c> file kept open from <see cref="SizeUploadBeforeTraceFileOpensAsync" /> that no transfer
    /// took, as when its <c>-D</c> file cannot be opened.
    /// </summary>
    /// <returns>A task that completes when it is closed.</returns>
    private ValueTask CloseUploadNoTransferTookFromTraceSizingAsync() =>
        uploadKeptFromTraceSizing is { } kept ? kept.Open.Content!.DisposeAsync() : ValueTask.CompletedTask;

    /// <summary>
    /// The opens of <c>-F</c> files that cannot be sought, made before the run's trace file opened and kept, by
    /// path and in part order, each for the first form build that reads that path
    /// (<see cref="TakeFormFileKeptFromTraceSizing" />).
    /// </summary>
    private readonly ConcurrentDictionary<string, ConcurrentQueue<FileOpenResult>> formFilesKeptFromTraceSizing = new();

    /// <summary>
    /// Sizes the <c>-F</c> file parts before the run's trace file opens and truncates one of them, handing the
    /// sizes to the form builder so a part whose file shrinks fails with exit 26 as curl 8.22.0's does (AF-0982).
    /// One that cannot be sought is not sized but kept open for the form build
    /// (<see cref="SizeAndCloseOrKeepFormFileAsync" />). Does nothing once the event output is open or without a
    /// trace file.
    /// </summary>
    /// <param name="options">The option group.</param>
    /// <returns>A task that completes when the files are sized or kept.</returns>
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
                await SizeAndCloseOrKeepFormFileAsync(part.Content, opened, content, sizes).ConfigureAwait(false);
            }
        }

        formFileSizesBeforeTrace = sizes;
    }

    /// <summary>
    /// Sizes and closes a <c>-F</c> file that can be sought, as a regular file can: the form build opens it again.
    /// One that cannot be sought, as a named pipe cannot, has no size and is kept open for the build, because a
    /// close would end its writer and a second open wait for another; curl 8.22.0 only <c>stat</c>s the file here
    /// (BL-6184, ADR-1523).
    /// </summary>
    /// <param name="path">The part's file.</param>
    /// <param name="opened">The successful open of the file.</param>
    /// <param name="content">The open file.</param>
    /// <param name="sizes">The sizes to add the file's to, by path.</param>
    /// <returns>A task that completes when the file is closed or kept.</returns>
    private async Task SizeAndCloseOrKeepFormFileAsync(string path, FileOpenResult opened, Stream content, Dictionary<string, long> sizes)
    {
        if (!content.CanSeek)
        {
            formFilesKeptFromTraceSizing.GetOrAdd(path, _ => new()).Enqueue(opened);
            return;
        }

        await content.DisposeAsync().ConfigureAwait(false);
        sizes[path] = opened.Length;
    }

    /// <summary>
    /// Takes the next open of <paramref name="path" /> kept from <see cref="SizeFormFilesBeforeTraceFileOpensAsync" />,
    /// whose file the caller closes.
    /// </summary>
    /// <param name="path">A form part's file.</param>
    /// <returns>The open, or <see langword="null" /> when none of the path is kept.</returns>
    private FileOpenResult? TakeFormFileKeptFromTraceSizing(string path) =>
        formFilesKeptFromTraceSizing.TryGetValue(path, out ConcurrentQueue<FileOpenResult>? opens) && opens.TryDequeue(out FileOpenResult? open)
            ? open
            : null;

    /// <summary>
    /// Closes each <c>-F</c> file kept open from <see cref="SizeFormFilesBeforeTraceFileOpensAsync" /> that no form
    /// build took, as when the transfer fails before its form is built.
    /// </summary>
    /// <returns>A task that completes when they are closed.</returns>
    private async Task CloseFormFilesNoBuildTookFromTraceSizingAsync()
    {
        foreach (FileOpenResult open in formFilesKeptFromTraceSizing.Values.SelectMany(opens => opens))
        {
            await open.Content!.DisposeAsync().ConfigureAwait(false);
        }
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
