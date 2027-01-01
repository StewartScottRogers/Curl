using System.Globalization;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// Uploads the <c>-T</c> message to a mailbox with <c>APPEND</c>, as curl 8.21.0's
/// <c>imap_perform_append</c> does and as measured with <c>Record-CurlExchange.ps1 -Imap</c>
/// (BL-557).
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><c>--crlf</c> is exit 25 <c>Cannot APPEND with CRLF conversion making size unknown</c>,
/// checked before anything else (CGR-106, measured on curl 8.22.0: it wins over a missing
/// mailbox and over <c>-T -</c>); it sends no <c>APPEND</c>. An empty file is the exception: conversion cannot change its
/// size, so it is appended as <c>{0}</c> (STD-585, measured on curl 8.24.0).</item>
/// <item><c>-B</c> off Windows converts too, so a non-empty upload is exit 25 <c>Cannot APPEND with unknown input file
/// size</c>, also ahead of a missing mailbox; <c>--crlf</c> with it keeps the <c>--crlf</c> message (BL-7709, measured on
/// curl 8.24.0 on Linux).</item>
/// <item>No mailbox in the URL is exit 3 <c>Cannot APPEND without a mailbox.</c>, and an
/// upload whose size cannot be known first (it cannot seek, as with <c>-T -</c>) exit 25
/// <c>Cannot APPEND with unknown input file size</c>; neither sends <c>APPEND</c>.</item>
/// <item>Otherwise <c>APPEND mailbox (\Flag ...) {n}</c> is sent, the mailbox as
/// <see cref="ImapQuoting" /> writes it, then each <c>--upload-flags</c> name with a
/// <c>\</c> and its first letter in capitals, in the order given (the command line gives
/// curl's), and no parentheses at all when there is none. A <c>UID</c> or other URL
/// parameter changes nothing.</item>
/// <item>A <c>+</c> continuation is answered with the message's n bytes and a CRLF; any other
/// answer is exit 25 with curl's error text and nothing uploaded. The completion then read
/// is a success when <c>OK</c> and exit 25 otherwise, the bytes sent reported either way as
/// <c>%{size_upload}</c>.</item>
/// </list>
/// </remarks>
internal sealed class ImapAppend(ImapControlChannel channel, ITransferContext context)
{
    private const int ReadBufferSize = 64 * 1024;

    private static readonly Func<string, bool> NoUntagged = static _ => false;

    private long uploaded;

    /// <summary>
    /// Gets whether the message was sent in answer to the continuation, after which curl
    /// 8.21.0 counts a failure as the command's completion and leaves the connection intact
    /// (BL-559).
    /// </summary>
    public bool IsMessageSent { get; private set; }

    /// <summary>Gets whether <c>-B</c> asks for the upload's line endings to be converted, as it does off Windows.</summary>
    public bool ConvertsAsciiUploads { get; init; }

    /// <summary>
    /// Appends <paramref name="upload" /> to <paramref name="mailbox" />. The caller sends
    /// <c>LOGOUT</c> afterwards, whatever this returns.
    /// </summary>
    /// <param name="mailbox">The URL's decoded mailbox, or <see langword="null" /> when it names none.</param>
    /// <param name="upload">The message to upload, from its current position.</param>
    /// <returns>A success, or the failure that stopped the upload.</returns>
    /// <exception cref="ImapResponseMissingException">The server closed before a response was complete.</exception>
    public async ValueTask<TransferResult> AppendAsync(string? mailbox, Stream upload)
    {
        if (RefusalBeforeAppend(mailbox, upload) is { } refusal)
        {
            return refusal;
        }

        long size = Math.Max(0, upload.Length - upload.Position);
        await channel.SendCommandAsync(AppendCommandOf(mailbox!, size)).ConfigureAwait(false);
        context.Progress.ReportCountersReset();
        ImapResponse answer = await ReadResponseAsync(acceptsContinuation: true).ConfigureAwait(false);
        if (answer.Status != ImapResponseStatus.Continuation)
        {
            return TransferResult.Failure(CurlExitCode.UploadFailed, ImapSessionMessages.UploadFailed);
        }

        await SendMessageAsync(upload, size).ConfigureAwait(false);
        ImapResponse completion = await ReadCompletionAsync().ConfigureAwait(false);
        TransferResult result = completion.Status == ImapResponseStatus.Ok
            ? TransferResult.Success(uploaded)
            : TransferResult.Failure(CurlExitCode.UploadFailed, ImapSessionMessages.UploadFailed, uploaded);
        return result with { Report = ReportOfUpload() };
    }

    /// <summary>
    /// Why no <c>APPEND</c> is sent: line-ending conversion over anything but a file known to be empty, then no mailbox,
    /// then an upload of unknown size; <see langword="null" /> when none applies.
    /// </summary>
    private TransferResult? RefusalBeforeAppend(string? mailbox, Stream upload)
    {
        if (ConversionRefusal() is { } message && !IsKnownEmpty(upload))
        {
            return TransferResult.Failure(CurlExitCode.UploadFailed, message);
        }

        if (mailbox is null)
        {
            return TransferResult.Failure(CurlExitCode.UrlMalformat, ImapSessionMessages.AppendWithoutMailbox);
        }

        return upload.CanSeek ? null : TransferResult.Failure(CurlExitCode.UploadFailed, ImapSessionMessages.AppendWithUnknownSize);
    }

    /// <summary>
    /// The message that refuses a conversion of the upload's line endings, or <see langword="null" /> when none is asked
    /// for. curl names the unknown size under <c>-B</c> alone, and the conversion under <c>--crlf</c> (BL-7709).
    /// </summary>
    private string? ConversionRefusal()
    {
        if (context.ConvertLineEndings)
        {
            return ImapSessionMessages.AppendWithCrlfConversion;
        }

        return context.UseAscii && ConvertsAsciiUploads ? ImapSessionMessages.AppendWithUnknownSize : null;
    }

    private static bool IsKnownEmpty(Stream upload) => upload.CanSeek && upload.Length <= upload.Position;

    /// <summary>The report of the bytes sent so far, or <see langword="null" /> when none were (STD-581).</summary>
    public TransferReport? ReportOfBytesSent() => uploaded == 0 ? null : ReportOfUpload();

    /// <summary>
    /// The report of the upload: the bytes sent as both the upload size and the request size, and the method
    /// <see cref="MailRequestOptions.UploadMethod" /> names, as curl 8.23.0 reports an <c>APPEND</c>.
    /// </summary>
    private TransferReport ReportOfUpload() =>
        new() { UploadSize = uploaded, RequestSize = uploaded, Method = (context.Mail ?? new MailRequestOptions()).UploadMethod };

    /// <summary>
    /// The <c>APPEND</c> command for <paramref name="size" /> bytes to <paramref name="mailbox" />,
    /// with the <c>--upload-flags</c> flags in parentheses when there are any.
    /// </summary>
    private string AppendCommandOf(string mailbox, long size)
    {
        IReadOnlyList<string> flags = context.Mail?.UploadFlags ?? [];
        string flagList = flags.Count == 0
            ? string.Empty
            : " (" + string.Join(' ', flags.Select(static name => "\\" + name[..1].ToUpperInvariant() + name[1..])) + ")";
        return string.Create(CultureInfo.InvariantCulture, $"APPEND {ImapQuoting.AtomOrQuoted(mailbox)}{flagList} {{{size}}}");
    }

    /// <summary>
    /// Sends the message's bytes, reporting each piece to the progress meter against
    /// <paramref name="size" />, then, after the <c>-v</c> line curl writes once the literal is
    /// sent, the CRLF that ends the <c>APPEND</c> command.
    /// </summary>
    private async ValueTask SendMessageAsync(Stream upload, long size)
    {
        byte[] buffer = new byte[ReadBufferSize];
        int read;
        context.Progress.ReportDataPhaseBegan();
        while ((read = await upload.ReadAsync(buffer, context.CancellationToken).ConfigureAwait(false)) > 0)
        {
            await channel.SendBytesAsync(buffer.AsMemory(0, read)).ConfigureAwait(false);
            uploaded += read;
            context.Progress.ReportUploaded(uploaded, size);
        }

        // curl applies --speed-limit to the data only, not to the wait for the APPEND's completion (STD-485).
        context.Progress.ReportControlPhaseBegan();

        context.Events.ReportInfo(uploaded == 0 ? ImapInfoLines.RequestSent : ImapInfoLines.UploadSent(uploaded));
        await channel.SendLineAsync(string.Empty).ConfigureAwait(false);
        IsMessageSent = true;
    }

    /// <summary>
    /// Reads the <c>APPEND</c>'s completion. <c>-m</c> passing during this wait, like the pingpong timeout, is exit 28
    /// <c>Timeout was reached</c> in curl 8.24.0, not the transfer's own <c>Operation timed out</c> (STD-468) and not
    /// <c>server response timeout</c> (STD-515).
    /// </summary>
    private async ValueTask<ImapResponse> ReadCompletionAsync()
    {
        try
        {
            return await ReadResponseAsync(acceptsContinuation: false).ConfigureAwait(false);
        }
        catch (ServerResponseTimeoutException)
        {
            throw new ReplyToMessageTimeoutException();
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw new ReplyToMessageTimeoutException();
        }
    }

    private async ValueTask<ImapResponse> ReadResponseAsync(bool acceptsContinuation) =>
        await channel.ReadResponseAsync(NoUntagged, acceptsContinuation).ConfigureAwait(false)
            ?? throw new ImapResponseMissingException(channel.LastReadFailure);
}
