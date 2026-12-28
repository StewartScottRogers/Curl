using Curl.Cli;
using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// -r and -C: the byte range and resume offset.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Parses the <c>-r</c> / <c>--range</c> text, when there is any.
    /// </summary>
    /// <param name="rangeText">The text, or <see langword="null" /> when <c>-r</c> was not given.</param>
    /// <returns>
    /// The range, or <see langword="null" /> for the whole resource and for text that names no
    /// range. Every handler also gets the text as <see cref="ITransferContext.RangeText" />, as
    /// curl 8.21.0 hands it on: HTTP, RTSP and WebSocket send it verbatim, FTP and file parse it
    /// themselves (<c>Curl_range</c>), SFTP parses it after <c>STAT</c> (<c>Curl_ssh_range</c>),
    /// and the rest, SCP among them, ignore it (BL-386, BL-1322 Notes, BL-1396).
    /// </returns>
    private static ByteRange? ParseRange(string? rangeText)
    {
        ByteRange? range = null;
        _ = rangeText is not null && ByteRangeParser.TryParse(rangeText, out range);
        return range;
    }

    /// <summary>
    /// Works out the offset a transfer to <paramref name="outputFile" /> resumes from.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="outputFile">The file: the <c>-o</c> value, after <see cref="WindowsOutputFileNameSanitizer" /> on Windows.</param>
    /// <returns>
    /// For <c>-C -</c>, the size of <paramref name="outputFile" />, or <see langword="null" />
    /// when it cannot be opened, since curl 8.21.0 then transfers the whole resource; otherwise
    /// the <c>-C</c> offset, or <see langword="null" /> when <c>-C</c> was not given.
    /// </returns>
    private async Task<long?> ResolveResumeFromAsync(CommandLineOptions options, string outputFile)
    {
        if (!options.ResumeFromOutputSize)
        {
            return options.ResumeFrom;
        }

        if (OutputPaths.IsSpecialFile(outputFile))
        {
            // curl asks <c>stat</c> for the size, which is 0 for a named pipe; opening one for reading waits for a writer.
            UpdateLibcurlTransfer(entry => entry with { OutputFileSize = 0 });

            return 0;
        }

        FileOpenResult existing = await fileSystem
            .OpenForReadAsync(outputFile, CancellationToken.None)
            .ConfigureAwait(false);

        if (existing.Content is not { } content)
        {
            return await UnopenableResumeOffsetAsync(outputFile, existing.Status).ConfigureAwait(false);
        }

        await content.DisposeAsync().ConfigureAwait(false);
        UpdateLibcurlTransfer(entry => entry with { OutputFileSize = existing.Length });

        return existing.Length;
    }

    /// <summary>
    /// Gives <c>-C -</c>'s offset for an output file that cannot be opened for reading. Off Windows curl asks <c>stat</c>
    /// for its size and then opens it for appending, so a directory or a mode-000 file ends in <c>curl: cannot open</c>
    /// and exit 23 with no request (curl 8.24.0, measured, BL-7194); any offset past zero takes that path.
    /// </summary>
    /// <param name="outputFile">The file.</param>
    /// <param name="status">Why it could not be opened for reading.</param>
    /// <returns>1 when it cannot be opened for appending either; otherwise <see langword="null" />.</returns>
    private async Task<long?> UnopenableResumeOffsetAsync(string outputFile, FileAccessStatus status)
    {
        if (runsOnWindows || status is not (FileAccessStatus.IsDirectory or FileAccessStatus.AccessDenied))
        {
            return null;
        }

        FileOpenResult appendable = await fileSystem
            .OpenForWriteAsync(outputFile, FileWriteMode.Append, DeferredOutputFileStream.CreateMode, CancellationToken.None)
            .ConfigureAwait(false);
        if (appendable.Content is not { } content)
        {
            return 1;
        }

        await content.DisposeAsync().ConfigureAwait(false);
        return null;
    }
}
