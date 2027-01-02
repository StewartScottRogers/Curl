using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Smb;

/// <summary>
/// Downloads or uploads the URL's file over an SMBv1 session already set up, in curl
/// 8.21.0's order (<c>smb_request_state</c>): TREE_CONNECT_ANDX to the share, NT_CREATE_ANDX
/// to open the file, then for a download READ_ANDX until a read returns fewer than
/// <see cref="SmbReadRequest.MaxPayloadSize" /> bytes, writing each read's bytes to the
/// output, or for an upload (<see cref="ITransferContext.Upload" />) WRITE_ANDX until the
/// server has written the source's size; then CLOSE and TREE_DISCONNECT.
/// </summary>
/// <remarks>
/// A file that shrinks during the transfer fails it (ADR-1825), after the close and disconnect: a download whose
/// reads end before the size the open gave is exit 18, and an upload whose source ends early is exit 26.
/// The other outcomes, as measured: a refused tree connect ends the transfer at once with exit 78
/// (exit 9 for the DOS error <c>ERRnoaccess</c>); a refused or short open sends only the
/// tree disconnect and ends the same way; a negative file size (exit 8), a refused read
/// (exit 56), a failed output write (exit 23) or a refused write (exit 25) closes the file
/// and disconnects first. The close and tree disconnect responses are not checked. A frame
/// the reader refuses (exit 56), or a request the connection cannot send (exit 55) or whose
/// reply it cannot receive (exit 56), ends the transfer at once, and a tree connect or open whose
/// bytes would pass 1024 is exit 63 with nothing sent, as curl closes the connection on
/// either. An upload counts the bytes each write response says were written, as curl's
/// <c>%{size_upload}</c> does, and writes the next piece from there. A download under
/// <c>-I</c> ends at the first bytes read with exit 8, and one past <c>--max-filesize</c>
/// writes the bytes allowed and ends with exit 63; both close the file and disconnect first.
/// A download honours <c>-C</c> and <c>-r</c> (BL-6381, <see cref="SmbReadWindow" />): it reads from the offset,
/// stops at the range's last byte or the end of the file, and counts only those bytes; a resume past the end
/// of the file is exit 36 and a range starting past it exit 33, with nothing written.
/// An upload replaces the remote file unless it has <c>-a</c> or <c>-C</c> (BL-6990, ADR-1694): then the file is
/// opened without truncation and the source is written at its end, never over its bytes. <c>-C</c> first skips
/// that many bytes of the source, and <c>-C -</c> as many as the remote file holds, as curl's FTP upload does; with
/// nothing left to send no write is made, and a negative file size is exit 8 with nothing written.
/// </remarks>
/// <param name="connection">The connection the session was set up on.</param>
/// <param name="reader">Reads the server's messages from <paramref name="connection" />.</param>
/// <param name="userId">The UID the session setup response assigned.</param>
/// <param name="context">The transfer: its output or upload source, progress, <c>-R</c> and cancellation.</param>
internal sealed class SmbFileTransfer(IConnection connection, SmbMessageReader reader, ushort userId, ITransferContext context)
{
    // SMB_ERR_NOACCESS: ERRDOS class 0x01, ERRnoaccess 0x0005, as the status reads on the wire.
    private const uint DosNoAccess = 0x00050001;

    // A file another client holds open in a way that shuts this open out: ERRDOS ERRbadshare 0x0020, or
    // STATUS_SHARING_VIOLATION from a server answering with NT statuses.
    private const uint DosSharingViolation = 0x00200001;

    private const uint NtSharingViolation = 0xC0000043;

    private readonly SmbTransferLog log = new(context.DiagnosticLog);

    /// <summary>Gets what the download has received and expects, which a timeout reports (BL-5329).</summary>
    public SmbReceiveCount ReceiveCount { get; init; } = new();

    /// <summary>Gets a value indicating whether the server offered <c>CAP_UNICODE</c>, so a name outside ASCII goes as UTF-16LE.</summary>
    public bool ServerTakesUnicode { get; init; }

    /// <summary>
    /// Gets a value indicating whether an upload is sent through <see cref="CrlfUploadStream" />, for <c>--crlf</c>,
    /// or <c>-B</c> off Windows. The bytes sent still number the source's own length, so the converted stream's
    /// end is cut off, as curl's is (ADR-2070).
    /// </summary>
    public bool ConvertsUploadLineEndings { get; init; }

    /// <summary>Connects to the share, downloads or uploads the file and disconnects.</summary>
    /// <param name="hostName">The host name the transfer connected to, sent in the tree connect.</param>
    /// <param name="path">The share and file the URL names.</param>
    /// <returns>The transfer's outcome.</returns>
    public async ValueTask<TransferResult> TransferAsync(string hostName, SmbUrlPath path)
    {
        if (SmbTreeConnectRequest.Encode(hostName, path.Share, userId, ServerTakesUnicode) is not { } treeConnect)
        {
            return MessageTooLarge();
        }

        SmbReceivedMessage reply = await ExchangeAsync(treeConnect).ConfigureAwait(false);
        if (reply.Bytes is not { } connected)
        {
            return ReceiveFailure(reply);
        }

        uint status = SmbMessageHeader.ReadStatus(connected);
        if (status != 0)
        {
            log.Refused("tree connect", status);
            return RefusalFailure(status);
        }

        ushort treeId = SmbMessageHeader.ReadTreeId(connected);
        log.TreeConnected(path.Share, treeId);
        return await OpenAsync(treeId, path.FilePath).ConfigureAwait(false);
    }

    private static TransferResult MessageTooLarge() =>
        TransferResult.Failure(CurlExitCode.FilesizeExceeded, SmbMessages.MessageTooLarge);

    private static TransferResult ReceiveFailure(SmbReceivedMessage message) =>
        TransferResult.Failure(message.ExitCode, message.ErrorMessage!);

    private static TransferResult RefusalFailure(uint status) => status switch
    {
        DosNoAccess => TransferResult.Failure(CurlExitCode.RemoteAccessDenied, SmbMessages.RemoteAccessDenied),
        DosSharingViolation or NtSharingViolation => TransferResult.Failure(CurlExitCode.RemoteAccessDenied, SmbMessages.RemoteFileInUse),
        _ => TransferResult.Failure(CurlExitCode.RemoteFileNotFound, SmbMessages.RemoteFileNotFound),
    };

    private static int BytesAcceptedBy(IOException exception) =>
        exception is OutputWriteFailedException failed ? failed.BytesAccepted : 0;

    // An upload's result carries the bytes written as %{size_upload}, and none downloaded.
    private static TransferResult Uploaded(TransferResult result, long written) =>
        result with { BytesTransferred = written, Report = new TransferReport { UploadSize = written } };

    // A failure after the file was open keeps what the transfer had moved and reported.
    private static TransferResult ReceiveFailureAfter(SmbReceivedMessage message, TransferResult outcome) =>
        ReceiveFailure(message) with { BytesTransferred = outcome.BytesTransferred, Report = outcome.Report };

    private async ValueTask<TransferResult> OpenAsync(ushort treeId, byte[] filePath)
    {
        if (SmbOpenRequest.Encode(filePath, userId, treeId, OpenPurpose(), ServerTakesUnicode) is not { } open)
        {
            return MessageTooLarge();
        }

        SmbReceivedMessage reply = await ExchangeAsync(open).ConfigureAwait(false);
        if (reply.Bytes is not { } opened)
        {
            return ReceiveFailure(reply);
        }

        if (!SmbOpenResponse.TryRead(opened, out SmbOpenResponse? file))
        {
            uint status = SmbMessageHeader.ReadStatus(opened);
            log.Refused("open", status);
            return await DisconnectAsync(treeId, RefusalFailure(status)).ConfigureAwait(false);
        }

        log.Opened(file!.EndOfFile);
        (TransferResult outcome, bool frameRefused) = await MoveFileAsync(treeId, file!).ConfigureAwait(false);
        return frameRefused ? outcome : await CloseAsync(treeId, file!.FileId, outcome).ConfigureAwait(false);
    }

    private bool AddsToRemoteFile => context.Append || context.ResumeUploadFromUnknownOffset || context.ResumeFrom > 0;

    private SmbOpenPurpose OpenPurpose() =>
        context.Upload is null ? SmbOpenPurpose.Read
        : AddsToRemoteFile ? SmbOpenPurpose.Append
        : SmbOpenPurpose.Overwrite;

    // The outcome, and whether it is a frame the reader refused, which ends the transfer
    // without closing the file.
    private async ValueTask<(TransferResult Outcome, bool FrameRefused)> MoveFileAsync(ushort treeId, SmbOpenResponse file)
    {
        if (context.Upload is { } upload)
        {
            return AddsToRemoteFile
                ? await AppendFileAsync(treeId, file, upload).ConfigureAwait(false)
                : await WriteFileAsync(treeId, file.FileId, upload, 0).ConfigureAwait(false);
        }

        return file.EndOfFile < 0
            ? (UnusableFileSize(), false)
            : await ReadFileAsync(treeId, file).ConfigureAwait(false);
    }

    private static TransferResult UnusableFileSize() =>
        TransferResult.Failure(CurlExitCode.WeirdServerReply, SmbMessages.WeirdServerReply);

    // Writes the source, less what -C says the server already holds, at the end of the remote file.
    private async ValueTask<(TransferResult Outcome, bool FrameRefused)> AppendFileAsync(ushort treeId, SmbOpenResponse file, Stream upload)
    {
        if (file.EndOfFile < 0)
        {
            return (UnusableFileSize(), false);
        }

        long offset = context.ResumeUploadFromUnknownOffset ? file.EndOfFile : context.ResumeFrom.GetValueOrDefault();
        upload.Position += Math.Clamp(offset, 0, Math.Max(0, upload.Length - upload.Position));
        return upload.Position < upload.Length
            ? await WriteFileAsync(treeId, file.FileId, upload, file.EndOfFile).ConfigureAwait(false)
            : (Uploaded(TransferResult.Success(0), 0), false);
    }

    private async ValueTask<(TransferResult Outcome, bool FrameRefused)> ReadFileAsync(ushort treeId, SmbOpenResponse file)
    {
        if (SmbReadWindow.Resolve(context, file.EndOfFile, out CurlExitCode windowExitCode) is not { } window)
        {
            return (RangeRefused(windowExitCode), false);
        }

        return await ReadWindowAsync(window, treeId, file).ConfigureAwait(false);
    }

    private async ValueTask<(TransferResult Outcome, bool FrameRefused)> ReadWindowAsync(SmbReadWindow window, ushort treeId, SmbOpenResponse file)
    {
        long expected = window.End - window.Start;
        ReceiveCount.Expected = expected;
        context.Progress.ReportDownloaded(0, expected);
        long received = 0;
        while (!window.EndsAt(window.Start + received))
        {
            (TransferResult? stop, bool frameRefused, int delivered, bool last) = await ReadStepAsync(window, treeId, file.FileId, received).ConfigureAwait(false);
            if (stop is { } stopped)
            {
                return (stopped, frameRefused);
            }

            received += delivered;
            ReceiveCount.Received = received;
            context.Progress.ReportDownloaded(received, expected);
            if (last)
            {
                break;
            }
        }

        return (DownloadOutcome(expected, received, file), false);
    }

    // A download that ends short of the bytes the open response promised is a partial file.
    private TransferResult DownloadOutcome(long expected, long received, SmbOpenResponse file) =>
        received < expected
            ? TransferResult.Failure(CurlExitCode.PartialFile, SmbMessages.DownloadEndedEarly(expected - received), received)
            : TransferResult.Success(received, context.RemoteTime ? file.LastChangeTimeUtc : null);

    // One read inside the window, delivered to the output: the failure that ends the transfer
    // (and whether it is a frame the reader refused), else the bytes delivered and whether the
    // read was short, which ends a download that does not stop at the window's end.
    private async ValueTask<(TransferResult? Stop, bool FrameRefused, int Delivered, bool Last)> ReadStepAsync(SmbReadWindow window, ushort treeId, ushort fileId, long received)
    {
        long offset = window.Start + received;
        (ReadOnlyMemory<byte> piece, TransferResult? failure, bool frameRefused) = await ReadPieceAsync(treeId, fileId, offset, received).ConfigureAwait(false);
        if (failure is not null)
        {
            return (failure, frameRefused, 0, true);
        }

        ReadOnlyMemory<byte> data = window.Trim(piece, offset);
        ReportDataReceived(data.Span);
        TransferResult? stopped = await DeliverAsync(data, received).ConfigureAwait(false);
        return (stopped, false, data.Length, piece.Length < SmbReadRequest.MaxPayloadSize);
    }

    // One READ_ANDX at offset: the bytes the server returned, or the failure that ends the transfer
    // and whether it is a frame the reader refused; received is the bytes delivered so far.
    private async ValueTask<(ReadOnlyMemory<byte> Data, TransferResult? Failure, bool FrameRefused)> ReadPieceAsync(ushort treeId, ushort fileId, long offset, long received)
    {
        SmbReceivedMessage reply = await ExchangeAsync(SmbReadRequest.Encode(userId, treeId, fileId, offset)).ConfigureAwait(false);
        if (reply.Bytes is not { } read)
        {
            return (default, ReceiveFailure(reply) with { BytesTransferred = received }, true);
        }

        return SmbReadResponse.ReadDataOrRefusal(read, out ReadOnlyMemory<byte> data) is { } refused
            ? (default, TransferResult.Failure(CurlExitCode.RecvError, refused, received), false)
            : (data, null, false);
    }

    private static TransferResult RangeRefused(CurlExitCode exitCode) =>
        exitCode == CurlExitCode.BadDownloadResume
            ? TransferResult.Failure(exitCode, SmbMessages.BadDownloadResume)
            : TransferResult.Failure(exitCode, SmbMessages.RangeNotDelivered);

    // Writes as many bytes as the source holds from where it stands into the file from fileOffset
    // on, one piece of at most SmbWriteRequest.MaxDataLength bytes per request; the handler has
    // checked the source can seek. An unconverted piece is read from where the server's count of
    // bytes written so far ends. A converted stream cannot seek, so it is read straight through,
    // as curl's is.
    private async ValueTask<(TransferResult Outcome, bool FrameRefused)> WriteFileAsync(ushort treeId, ushort fileId, Stream upload, long fileOffset)
    {
        long start = upload.Position;
        long size = Math.Max(0, upload.Length - start);
        byte[] buffer = new byte[SmbWriteRequest.MaxDataLength];
        long written = 0;
        Stream source = ConvertsUploadLineEndings ? new CrlfUploadStream(upload) : upload;
        while (true)
        {
            int dataLength = (int)Math.Min(size - written, SmbWriteRequest.MaxDataLength);
            if (source.CanSeek)
            {
                source.Position = start + written;
            }

            int read = await source.ReadAtLeastAsync(buffer.AsMemory(0, dataLength), dataLength, throwOnEndOfStream: false, context.CancellationToken)
                .ConfigureAwait(false);
            if (read == 0 && dataLength > 0)
            {
                string endedEarly = SmbMessages.UploadSourceEndedEarly(written, size);
                return (Uploaded(TransferResult.Failure(CurlExitCode.ReadError, endedEarly), written), false);
            }

            SmbReceivedMessage reply = await ExchangeAsync(SmbWriteRequest.Encode(userId, treeId, fileId, fileOffset + written, buffer.AsSpan(0, read)))
                .ConfigureAwait(false);
            if (reply.Bytes is not { } answered)
            {
                return (Uploaded(ReceiveFailure(reply), written), true);
            }

            if (!SmbWriteResponse.TryReadCount(answered, out int count))
            {
                return (Uploaded(TransferResult.Failure(CurlExitCode.UploadFailed, SmbMessages.UploadFailed), written), false);
            }

            written += count;
            context.Progress.ReportUploaded(written, size);
            if (written >= size)
            {
                return (Uploaded(TransferResult.Success(written), written), false);
            }
        }
    }

    // A read's bytes are -v's "{ [N bytes data]" line, as curl's client writer traces them;
    // an empty read, the end of the file, writes nothing to trace.
    private void ReportDataReceived(ReadOnlySpan<byte> data)
    {
        if (!data.IsEmpty)
        {
            context.Events.ReportDataReceived(data);
        }
    }

    // A read's bytes pass through curl's download writer (lib/sendf.c cw_download_write):
    // under -I the first bytes end the download with exit 8 and write nothing; past
    // --max-filesize, counted from the file's first byte, the bytes still allowed are
    // written and the download ends with exit 63. Null means carry on reading.
    private async ValueTask<TransferResult?> DeliverAsync(ReadOnlyMemory<byte> data, long offset)
    {
        if (context.NoBody && !data.IsEmpty)
        {
            return TransferResult.Failure(CurlExitCode.WeirdServerReply, SmbMessages.WeirdServerReply, offset);
        }

        long allowed = context.MaxFileSize is > 0 and long max ? Math.Min(max - offset, data.Length) : data.Length;
        if (await WriteAsync(data[..(int)allowed], offset).ConfigureAwait(false) is { } writeFailure)
        {
            return writeFailure;
        }

        return allowed < data.Length
            ? TransferResult.Failure(CurlExitCode.FilesizeExceeded, SmbMessages.MaxFileSizeExceeded(context.MaxFileSize!.Value, offset + allowed), offset + allowed)
            : null;
    }

    private async ValueTask<TransferResult?> WriteAsync(ReadOnlyMemory<byte> data, long offset)
    {
        try
        {
            await context.Output.WriteAsync(data, context.CancellationToken).ConfigureAwait(false);
            return null;
        }
        catch (IOException exception)
        {
            return TransferResult.Failure(
                CurlExitCode.WriteError,
                SmbMessages.OutputWriteFailed(data.Length, BytesAcceptedBy(exception)),
                offset);
        }
    }

    private async ValueTask<TransferResult> CloseAsync(ushort treeId, ushort fileId, TransferResult outcome)
    {
        SmbReceivedMessage reply = await ExchangeAsync(SmbCloseRequest.Encode(userId, treeId, fileId)).ConfigureAwait(false);
        return reply.Bytes is null
            ? ReceiveFailureAfter(reply, outcome)
            : await DisconnectAsync(treeId, outcome).ConfigureAwait(false);
    }

    private async ValueTask<TransferResult> DisconnectAsync(ushort treeId, TransferResult outcome)
    {
        SmbReceivedMessage reply = await ExchangeAsync(SmbTreeDisconnectRequest.Encode(userId, treeId)).ConfigureAwait(false);
        return reply.Bytes is null ? ReceiveFailureAfter(reply, outcome) : outcome;
    }

    // A request that cannot be sent fails the exchange with exit 55, as smb_send_and_recv
    // returns the send error; one that cannot be answered, with the reader's exit 56.
    private async ValueTask<SmbReceivedMessage> ExchangeAsync(byte[] request)
    {
        try
        {
            await connection.WriteAsync(request, context.CancellationToken).ConfigureAwait(false);
            await connection.FlushAsync(context.CancellationToken).ConfigureAwait(false);
        }
        catch (IOException exception)
        {
            return SmbIoFailures.SendFailed(exception);
        }

        return await reader.ReceiveAsync(context.CancellationToken).ConfigureAwait(false);
    }
}
