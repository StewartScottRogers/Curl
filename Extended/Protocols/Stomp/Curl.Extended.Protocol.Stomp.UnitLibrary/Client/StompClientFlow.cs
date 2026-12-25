using Curl.Extended.Protocol.Stomp.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Stomp.Client;

/// <summary>
/// The STOMP 1.2 exchange over any byte transport (ADR-1059): <c>CONNECT</c> and <c>CONNECTED</c>, then with a body
/// <c>SEND</c> (asking for a <c>RECEIPT</c>, so a message the broker refuses ends the transfer with exit 8, and one that answers nothing within five seconds with exit 28) and a <c>DISCONNECT</c> whose <c>RECEIPT</c> confirms the server processed it, otherwise
/// <c>SUBSCRIBE</c> and each <c>MESSAGE</c> body written to the output, its delivery confirmed (ADR-1688) and then acknowledged, until the server closes the connection.
/// An <c>ERROR</c> frame answering CONNECT ends the transfer with exit 67 (ADR-1251); any other <c>ERROR</c> frame, or any frame the exchange does not expect, with exit 8.
/// </summary>
internal sealed class StompClientFlow(IConnection transport, Stream output, ITransferProgress progress, TimeProvider timeProvider, CancellationToken cancellationToken)
{
    /// <summary>The <c>id</c> of the one subscription the flow makes.</summary>
    internal const string SubscriptionIdentifier = "0";

    /// <summary>The <c>ack</c> mode of the <c>SUBSCRIBE</c> frame (EXT-218): the broker keeps each message until the flow has written its body and sent an <c>ACK</c>, so a failed write loses nothing.</summary>
    internal const string SubscribeAckMode = "client-individual";

    /// <summary>The <c>receipt</c> the flow asks for on <c>SEND</c>, so the broker confirms or refuses the message before the flow goes on (ADR-1565).</summary>
    internal const string SendReceipt = "send";

    /// <summary>The <c>receipt</c> the flow asks for on <c>DISCONNECT</c>.</summary>
    internal const string DisconnectReceipt = "disconnect";

    /// <summary>How long the flow waits for the broker's answer to <c>SEND</c>, whatever <c>-m</c> says (ADR-1606): a broker that refuses a message without a <c>RECEIPT</c> or an <c>ERROR</c> (RabbitMQ's <c>reject-publish</c>) would otherwise stall the transfer.</summary>
    internal static readonly TimeSpan SendReceiptTimeout = TimeSpan.FromSeconds(5);

    private readonly StompFrameReader reader = new(transport, cancellationToken);

    /// <summary>The body bytes written to the output so far.</summary>
    internal long BytesWritten { get; private set; }

    /// <summary>The message body bytes sent in a <c>SEND</c> frame: 0 until that frame is written (BL-6715, ADR-1610).</summary>
    internal long BodyBytesSent { get; private set; }

    /// <summary>Runs the flow: sends <paramref name="body"/> to <paramref name="destination"/>, or subscribes to it when there is none.</summary>
    internal async ValueTask RunAsync(StompFrame connect, string destination, ReadOnlyMemory<byte>? body, string contentType = SendContentType)
    {
        await SendAsync(connect).ConfigureAwait(false);
        StompFrame connected = await ReceiveAsync("CONNECTED", CurlExitCode.LoginDenied).ConfigureAwait(false);
        if (connected.HeaderValue("version") != "1.2")
        {
            throw new StompClientException(CurlExitCode.WeirdServerReply, StompClientMessages.UnsupportedVersion(connected.HeaderValue("version")));
        }

        if (body is { } data)
        {
            await SendAsync(SendFrame(destination, data, contentType)).ConfigureAwait(false);
            BodyBytesSent = data.Length;
            await ReceiveSendReceiptAsync().ConfigureAwait(false);
            await SendAsync(new StompFrame("DISCONNECT", [new("receipt", DisconnectReceipt)], [])).ConfigureAwait(false);
            await ReceiveReceiptAsync(DisconnectReceipt).ConfigureAwait(false);
            return;
        }

        await SendAsync(new StompFrame("SUBSCRIBE", [new("id", SubscriptionIdentifier), new("destination", destination), new("ack", SubscribeAckMode)], [])).ConfigureAwait(false);
        await WriteMessagesUntilClosedAsync().ConfigureAwait(false);
    }

    /// <summary>The default <c>content-type</c> of a <c>SEND</c> frame (ADR-1209): the body is bytes as given, of no declared type; a <c>-H</c> content-type overrides it (ADR-1220).</summary>
    internal const string SendContentType = "application/octet-stream";

    /// <summary>Gives the <c>SEND</c> frame for <paramref name="body"/>, with its <c>content-length</c> so the body may hold NUL, its <c>content-type</c> and <c>persistent:true</c>, so the broker keeps a message it confirmed across its restart (ADR-1612).</summary>
    internal static StompFrame SendFrame(string destination, ReadOnlyMemory<byte> body, string contentType = SendContentType) =>
        new("SEND", [new("destination", destination), new("content-length", body.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)), new("content-type", contentType), new("persistent", "true"), new("receipt", SendReceipt)], body.ToArray());

    private async ValueTask SendAsync(StompFrame frame)
    {
        try
        {
            await transport.WriteAsync(StompFrameEncoding.Encode(frame), cancellationToken).ConfigureAwait(false);
            await transport.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            throw new StompClientException(CurlExitCode.SendError, StompClientMessages.SendFailed(frame.Command));
        }
    }

    private async ValueTask<StompFrame?> ReadFrameAsync()
    {
        try
        {
            return await reader.ReadAsync().ConfigureAwait(false);
        }
        catch (FormatException malformed)
        {
            throw new StompClientException(CurlExitCode.WeirdServerReply, malformed.Message);
        }
        catch (IOException)
        {
            throw new StompClientException(CurlExitCode.RecvError, StompClientMessages.Disconnected);
        }
    }

    private async ValueTask<StompFrame> ReceiveAsync(string expectedCommand, CurlExitCode errorFrameExitCode = CurlExitCode.WeirdServerReply)
    {
        StompFrame frame = await ReadFrameAsync().ConfigureAwait(false)
            ?? throw new StompClientException(CurlExitCode.RecvError, StompClientMessages.Disconnected);
        return frame.Command == expectedCommand ? frame : throw Unexpected(frame, errorFrameExitCode);
    }

    private async ValueTask ReceiveSendReceiptAsync()
    {
        using var expiry = new CancellationTokenSource(SendReceiptTimeout, timeProvider);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, expiry.Token);
        reader.Cancellation = either.Token;
        try
        {
            await ReceiveReceiptAsync(SendReceipt).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (expiry.IsCancellationRequested)
        {
            throw new StompClientException(CurlExitCode.OperationTimedOut, StompClientMessages.NoSendReceipt);
        }
        finally
        {
            reader.Cancellation = cancellationToken;
        }
    }

    private async ValueTask ReceiveReceiptAsync(string receiptIdentifier)
    {
        StompFrame receipt = await ReceiveAsync("RECEIPT").ConfigureAwait(false);
        if (receipt.HeaderValue("receipt-id") != receiptIdentifier)
        {
            throw Unexpected(receipt, CurlExitCode.WeirdServerReply);
        }
    }

    private async ValueTask WriteMessagesUntilClosedAsync()
    {
        for (StompFrame? frame = await ReadFrameAsync().ConfigureAwait(false); frame is not null; frame = await ReadFrameAsync().ConfigureAwait(false))
        {
            if (frame.Command != "MESSAGE")
            {
                throw Unexpected(frame, CurlExitCode.WeirdServerReply);
            }

            await WriteOutputAsync(frame.Body).ConfigureAwait(false);
            await AcknowledgeAsync(frame).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Sends the <c>ACK</c> for a written message, naming it by the <c>ack</c> header of its <c>MESSAGE</c> (STOMP 1.2, "ACK"). A message with no
    /// <c>ack</c> header cannot be named, and a connection the server already closed cannot take the frame: neither ends the transfer, since the body is written.
    /// </summary>
    private async ValueTask AcknowledgeAsync(StompFrame message)
    {
        string? acknowledgement = message.HeaderValue("ack");
        if (acknowledgement is null)
        {
            return;
        }

        try
        {
            await transport.WriteAsync(StompFrameEncoding.Encode(new StompFrame("ACK", [new("id", acknowledgement)], [])), cancellationToken).ConfigureAwait(false);
            await transport.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            // The server closed first; the body is already written, and an unacknowledged message is only delivered again.
        }
    }

    private static StompClientException Unexpected(StompFrame frame, CurlExitCode errorFrameExitCode) =>
        frame.Command == "ERROR"
            ? new(errorFrameExitCode, ServerErrorMessage(frame))
            : new(CurlExitCode.WeirdServerReply, StompClientMessages.UnexpectedFrame(frame.Command));

    private static string ServerErrorMessage(StompFrame frame)
    {
        string body = System.Text.Encoding.UTF8.GetString(frame.Body).Trim();
        return body.Length == 0
            ? StompClientMessages.ServerError(frame.HeaderValue("message"))
            : StompClientMessages.ServerError(frame.HeaderValue("message"), body);
    }

    private async ValueTask WriteOutputAsync(byte[] body)
    {
        try
        {
            await output.WriteAsync(body, cancellationToken).ConfigureAwait(false);
            // The ACK follows, so a loss the output would report only at the transfer's end must show now (ADR-1688).
            await OutputDeliveryConfirmation.FlushConfirmingDeliveryAsync(output, cancellationToken).ConfigureAwait(false);
            // The broker drops the message once it is acknowledged, so --retry must not empty it from the output (ADR-1692).
            await UnrepeatableOutput.FlushDeclaringUnrepeatableAsync(output, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            throw new StompClientException(CurlExitCode.WriteError, StompClientMessages.OutputWriteFailed(body.Length));
        }

        BytesWritten += body.Length;
        progress.ReportDownloaded(BytesWritten, null);
    }
}
