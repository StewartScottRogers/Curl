using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// Sends the commands of an SMTP session that has no message to send: <c>VRFY</c> for each
/// <c>--mail-rcpt</c>, the <c>-X</c> command for each <c>--mail-rcpt</c>, or, with no
/// recipient, the <c>-X</c> command alone or <c>HELP</c>, writing each reply to the output,
/// then <c>QUIT</c>. Each step and each failure's exit code was measured on curl 8.21.0 with
/// <c>Record-CurlExchange.ps1 -Smtp</c> (BL-543, ADR-0135).
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><c>VRFY</c> sends the address bare (<see cref="SmtpMailbox.Bare" />: its brackets,
/// and anything after the last <c>&gt;</c> of one starting <c>&lt;</c>, taken off), its host
/// part converted to an IDNA A-label, and
/// <c> SMTPUTF8</c> appended when the <c>EHLO</c> reply advertised <c>SMTPUTF8</c> and the
/// address is not all ASCII, all in the argv bytes of <see cref="SmtpCommandLineText" />. The
/// <c>-X</c> command and the recipient after it are sent as their argv bytes, unconverted,
/// <c> SMTPUTF8</c> appended only to <c>EXPN</c>, in capitals, when advertised.</item>
/// <item>A <c>VRFY</c> address holding a CR or LF is exit 43, <c>Refusing to send email address
/// with a CR or LF</c>, before its <c>VRFY</c> is sent, and <c>QUIT</c> is still sent, as
/// curl 8.22.0 does; a <c>-X</c> command's address is sent as it is, as curl's is (BL-2177).</item>
/// <item>Every reply line is written to the output exactly as it arrived, line end included,
/// unless <c>-I</c> asked for no body: each continuation line as it arrives, and the final
/// line once the reply is accepted. A reply is accepted when it is 2xx, or 553 for a
/// command about a recipient; any other is exit 8, <c>Command failed: 550</c>, after which
/// no further recipient is tried and <c>QUIT</c> is still sent.</item>
/// <item>The replies written count against <c>--max-filesize</c>: the write that would pass
/// it is cut at the limit and the commands end with exit 63, <c>Exceeded the maximum allowed
/// file size (N) with N bytes</c>; no further recipient is tried and <c>QUIT</c> is still
/// sent (BL-1386).</item>
/// <item>A reply the output refuses, as when <c>-o</c> names a file that cannot be created, is
/// exit 23 and ends the connection with no further command and no <c>QUIT</c>, as curl 8.24.0
/// does (STD-547).</item>
/// <item>The server closing before a reply is complete is exit 56, a reply line of 65536
/// bytes exit 100 with <c>QUIT</c>, as are the server response timeout (STD-587) and a reply line holding a NUL byte, exit 8 (STD-415).</item>
/// <item>Every result carries the bytes written as <see cref="TransferResult.BytesTransferred" />
/// and the last command reply's code as <see cref="TransferReport.ResponseCode" />;
/// <c>QUIT</c>'s reply changes neither.</item>
/// </list>
/// </remarks>
internal sealed class SmtpCommandTransfer(
    SmtpControlChannel channel, ITransferContext context, bool smtpUtf8Advertised, SmtpCommandLineText commandLineText)
{
    private const int AmbiguousRecipient = 553;

    private const string SmtpUtf8Keyword = " SMTPUTF8";

    private int responseCode = channel.LastReplyCode;

    private long written;

    /// <summary>
    /// Sends the command for each recipient in <paramref name="mail" />, or the one command
    /// when there is none, and closes the session.
    /// </summary>
    /// <param name="mail">The recipients and the <c>-X</c> command.</param>
    /// <returns>A success, or the failure that stopped the commands, with the report on it.</returns>
    public async ValueTask<TransferResult> SendAsync(MailRequestOptions mail)
    {
        TransferResult result;
        try
        {
            result = await SendCommandsWithinLimitAsync(mail).ConfigureAwait(false);
            if (result.ExitCode == CurlExitCode.Ok)
            {
                channel.Trace.DoingDone();
            }

            // A reply the output refused ends the connection with no QUIT, as curl 8.24.0 does (STD-547).
            if (result.ExitCode != CurlExitCode.WriteError)
            {
                await channel.QuitOrKeepAsync(result.ExitCode == CurlExitCode.Ok).ConfigureAwait(false);
            }
        }
        catch (SmtpReplyMissingException missing)
        {
            responseCode = channel.IsReplyUnfinished ? 0 : responseCode;

            // A server that closed its sending side still gets QUIT (measured with curl 8.24.0, BL-7544).
            await channel.QuitAfterFailureAsync().ConfigureAwait(false);
            result = TransferResult.Failure(CurlExitCode.RecvError, missing.Message);
        }
        catch (ServerResponseTimeoutException timedOut)
        {
            responseCode = 0;
            await channel.QuitAfterFailureAsync().ConfigureAwait(false);
            result = TransferResult.Failure(CurlExitCode.OperationTimedOut, timedOut.Message);
        }
        catch (SmtpNulByteInReplyException)
        {
            await channel.QuitAfterFailureAsync().ConfigureAwait(false);
            result = TransferResult.Failure(CurlExitCode.WeirdServerReply, SmtpSessionMessages.NulByteInResponseLine);
        }
        catch (InvalidDataException)
        {
            responseCode = 0;
            await channel.QuitAfterFailureAsync().ConfigureAwait(false);
            result = TransferResult.Failure(CurlExitCode.TooLarge, SmtpSessionMessages.ReplyLineTooLarge);
        }
        catch (SmtpSendFailedException failure)
        {
            result = TransferResult.Failure(CurlExitCode.SendError, failure.Message);
        }

        return result with
        {
            BytesTransferred = written,
            Report = new TransferReport { ResponseCode = responseCode, DownloadSize = written },
        };
    }

    private async ValueTask<TransferResult> SendCommandsWithinLimitAsync(MailRequestOptions mail)
    {
        try
        {
            return await SendCommandsAsync(mail).ConfigureAwait(false);
        }
        catch (SmtpMaxFileSizeExceededException exceeded)
        {
            return TransferResult.Failure(CurlExitCode.FilesizeExceeded, exceeded.Message);
        }
        catch (SmtpOutputWriteFailedException failure)
        {
            return TransferResult.Failure(CurlExitCode.WriteError, failure.Message);
        }
    }

    private async ValueTask<TransferResult> SendCommandsAsync(MailRequestOptions mail)
    {
        string? custom = string.IsNullOrEmpty(mail.CustomCommand) ? null : DecodeCustomCommand(commandLineText.ToWire(mail.CustomCommand));
        if (custom is null && !string.IsNullOrEmpty(mail.CustomCommand))
        {
            return TransferResult.Failure(CurlExitCode.UrlMalformat, SmtpSessionMessages.MalformedUrl);
        }

        if (mail.Recipients.Count == 0)
        {
            return await ExchangeAsync(custom ?? "HELP", recipientCommand: false).ConfigureAwait(false)
                ?? TransferResult.Success(0);
        }

        return await SendRecipientCommandsAsync(custom, mail.Recipients, mail.SendsMailboxHostAsWritten).ConfigureAwait(false);
    }

    /// <summary>Whether the <c>%</c> at <paramref name="index" /> is followed by two hexadecimal digits.</summary>
    private static bool IsPercentEscapeAt(string text, int index) =>
        index + 2 < text.Length && char.IsAsciiHexDigit(text[index + 1]) && char.IsAsciiHexDigit(text[index + 2]);

    /// <summary>
    /// Percent-decodes the <c>-X</c> command <paramref name="text" /> as curl does; <see langword="null" />
    /// when it holds a control character (CR, LF, TAB and the like), so one <c>-X</c> never sends two commands.
    /// </summary>
    private static string? DecodeCustomCommand(string text)
    {
        var decoded = new System.Text.StringBuilder(text.Length);
        for (int index = 0; index < text.Length; index++)
        {
            char next = text[index];
            if (next == '%' && IsPercentEscapeAt(text, index))
            {
                next = (char)Convert.ToByte(text.Substring(index + 1, 2), 16);
                index += 2;
            }

            if (next < ' ')
            {
                return null;
            }

            decoded.Append(next);
        }

        return decoded.ToString();
    }

    /// <summary>
    /// Sends <c>VRFY</c>, or the <c>-X</c> command <paramref name="custom" />, for each recipient
    /// in turn, stopping at the first one that fails.
    /// </summary>
    private async ValueTask<TransferResult> SendRecipientCommandsAsync(string? custom, IReadOnlyList<string> recipients, bool hostAsWritten)
    {
        foreach (string recipient in recipients)
        {
            if (IsRefusedVerifyAddress(custom, recipient))
            {
                return TransferResult.Failure(CurlExitCode.BadFunctionArgument, SmtpSessionMessages.AddressHasLineBreak);
            }

            if (await ExchangeAsync(RecipientCommand(custom, recipient, hostAsWritten), recipientCommand: true).ConfigureAwait(false) is { } failure)
            {
                return failure;
            }
        }

        return TransferResult.Success(0);
    }

    /// <summary>
    /// Whether <paramref name="recipient" /> is a <c>VRFY</c> address holding CR or LF. Measured on
    /// curl 8.22.0 (BL-2177): such an address is exit 43 before <c>VRFY</c> is sent, and <c>QUIT</c>
    /// still follows; a <c>-X</c> command's address is sent as it is.
    /// </summary>
    private static bool IsRefusedVerifyAddress(string? custom, string recipient) =>
        custom is null && recipient.AsSpan().IndexOfAny('\r', '\n') >= 0;

    private string RecipientCommand(string? custom, string recipient, bool hostAsWritten) =>
        custom is null ? VerifyCommand(recipient, hostAsWritten) : CustomRecipientCommand(custom, recipient);

    private string VerifyCommand(string recipient, bool hostAsWritten)
    {
        bool utf8 = smtpUtf8Advertised && SmtpMailbox.NeedsSmtpUtf8(recipient, commandLineText);
        return "VRFY " + SmtpMailbox.Bare(recipient, commandLineText, hostAsWritten) + (utf8 ? SmtpUtf8Keyword : string.Empty);
    }

    private string CustomRecipientCommand(string custom, string recipient)
    {
        bool utf8 = smtpUtf8Advertised && custom == "EXPN";
        return custom + " " + commandLineText.ToWire(recipient) + (utf8 ? SmtpUtf8Keyword : string.Empty);
    }

    /// <summary>
    /// Sends <paramref name="command" />, writes its reply, and returns the failure when the
    /// reply is not accepted.
    /// </summary>
    private async ValueTask<TransferResult?> ExchangeAsync(string command, bool recipientCommand)
    {
        await channel.SendAsync(command).ConfigureAwait(false);
        ReportTransferPhaseCounters();
        channel.Trace.CommandSent("COMMAND");
        SmtpReply reply = await channel.ReadReplyAsync(WriteAsync).ConfigureAwait(false) ?? throw new SmtpReplyMissingException(channel.LastReadFailure);
        responseCode = reply.Code;
        if (!reply.IsCompletion && !(recipientCommand && reply.Code == AmbiguousRecipient))
        {
            return TransferResult.Failure(CurlExitCode.WeirdServerReply, SmtpSessionMessages.CommandFailed("Command", reply.Code));
        }

        await WriteAsync(reply.FinalLine).ConfigureAwait(false);
        return null;
    }

    // Once per transfer, after its first command, as curl 8.24.0's meter shows it (measured, BL-7508).
    private void ReportTransferPhaseCounters()
    {
        if (!countersReset)
        {
            countersReset = true;
            context.Progress.ReportCountersReset();
        }
    }

    private bool countersReset;

    private async ValueTask WriteAsync(string line)
    {
        if (context.NoBody)
        {
            return;
        }

        byte[] bytes = Encoding.Latin1.GetBytes(line);
        long? limit = context.MaxFileSize;
        bool exceeds = written + bytes.Length > limit;
        if (exceeds)
        {
            bytes = bytes[..(int)(limit!.Value - written)];
        }

        context.Events.ReportDataReceived(bytes);
        try
        {
            await context.Output.WriteAsync(bytes, context.CancellationToken).ConfigureAwait(false);
        }
        catch (IOException exception)
        {
            throw new SmtpOutputWriteFailedException(bytes.Length, exception);
        }

        // curl 8.24.0's meter counts none of a command's reply, though %{size_download} does (measured, BL-7508).
        written += bytes.Length;
        if (exceeds)
        {
            throw new SmtpMaxFileSizeExceededException(limit!.Value, written);
        }
    }
}
