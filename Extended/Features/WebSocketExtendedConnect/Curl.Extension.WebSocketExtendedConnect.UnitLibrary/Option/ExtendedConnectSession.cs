using Curl.Protocol.Abstractions;
using Curl.WebSocket;

namespace Curl.Extension.WebSocketExtendedConnect.Option;

/// <summary>
/// Runs an open extended CONNECT WebSocket for one transfer: sends the <c>-d</c> data as one text message, writes
/// every data frame's payload to the output, answers each ping with a pong and the server's close with a close,
/// and ends when the server closes or ends its stream. A stream that ends inside a message, in a frame or between
/// a message's fragments, fails the transfer (RFC 6455 sections 5.2 and 5.4).
/// </summary>
internal static class ExtendedConnectSession
{
    private const string UnfinishedMessageError = "[WS] the stream ended inside a message";

    /// <summary>Runs <paramref name="channel" /> for <paramref name="context" />.</summary>
    /// <param name="channel">The open WebSocket.</param>
    /// <param name="context">The transfer, for its <c>-d</c> data, output and cancellation.</param>
    /// <returns>
    /// Success with the payload bytes written, or <see cref="CurlExitCode.RecvError" /> when the server's stream ended
    /// inside a message.
    /// </returns>
    internal static async Task<TransferResult> RunAsync(IExtendedConnectChannel channel, ITransferContext context)
    {
        CancellationToken cancellationToken = context.CancellationToken;
        await SendPostDataAsync(channel, context).ConfigureAwait(false);

        ReceivedMessages received = new(channel, context.Output);
        while (await channel.ReceiveAsync(cancellationToken).ConfigureAwait(false) is { } runs)
        {
            foreach (WsFrameRun run in runs)
            {
                if (run.Opcode == WsOpcode.Close)
                {
                    await channel.SendAsync(WsOpcode.Close, run.Payload, cancellationToken).ConfigureAwait(false);
                    await channel.CloseAsync(cancellationToken).ConfigureAwait(false);
                    return TransferResult.Success(received.BytesWritten);
                }

                await received.TakeAsync(run, cancellationToken).ConfigureAwait(false);
            }
        }

        return received.ResultAtStreamEnd();
    }

    private static async Task SendPostDataAsync(IExtendedConnectChannel channel, ITransferContext context)
    {
        if (context.PostData is { } data)
        {
            await channel.SendAsync(WsOpcode.Text, data, context.CancellationToken).ConfigureAwait(false);
        }
    }

    // The frames received before any close: each data payload is written, each ping answered.
    private sealed class ReceivedMessages(IExtendedConnectChannel channel, Stream output)
    {
        private bool isMessageUnfinished;

        internal long BytesWritten { get; private set; }

        internal async Task TakeAsync(WsFrameRun run, CancellationToken cancellationToken)
        {
            if (run.Opcode == WsOpcode.Ping)
            {
                await channel.SendAsync(WsOpcode.Pong, run.Payload, cancellationToken).ConfigureAwait(false);
            }
            else if (run.Opcode != WsOpcode.Pong)
            {
                isMessageUnfinished = !run.IsFinal || run.BytesLeft > 0;
                await output.WriteAsync(run.Payload, cancellationToken).ConfigureAwait(false);
                BytesWritten += run.Payload.Length;
            }
        }

        internal TransferResult ResultAtStreamEnd() =>
            isMessageUnfinished || channel.EndsInsideFrame
                ? TransferResult.Failure(CurlExitCode.RecvError, UnfinishedMessageError)
                : TransferResult.Success(BytesWritten);
    }
}
