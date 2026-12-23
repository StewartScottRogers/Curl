using System.Buffers.Binary;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Smb;

/// <summary>
/// Reads whole SMB messages from the connection as curl 8.21.0's <c>smb_recv_message</c>
/// does: into one buffer of <c>MAX_MESSAGE_SIZE</c> bytes, until the NetBIOS length says
/// the message is complete, with curl's checks on the frame and on the word and byte
/// counts.
/// </summary>
/// <param name="connection">The connection to read from.</param>
/// <param name="transferLog">
/// Where each received message's command and status is logged; <see langword="null" />, the
/// default, for nowhere.
/// </param>
internal sealed class SmbMessageReader(IConnection connection, SmbTransferLog? transferLog = null)
{
    /// <summary>curl's <c>MAX_MESSAGE_SIZE</c>, the most bytes one message may take.</summary>
    public const int MaxMessageSize = 0x9000;

    private const int WordCountOffset = SmbMessageHeader.Length;

    private readonly byte[] buffer = new byte[MaxMessageSize];

    /// <summary>
    /// Reads the next message, discarding whatever was left over from the one before, as
    /// <c>smb_pop_message</c> does.
    /// </summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>
    /// The message, holding every byte received for it (curl's <c>got</c>), which may run
    /// past its NetBIOS length; or exit 56 (<see cref="CurlExitCode.RecvError" />) with
    /// curl's message for a frame that is too large or too small, or whose byte count runs
    /// past it, for a server that closed the connection before the message was whole
    /// (ADR-1744), or for a read that threw an <see cref="IOException" />
    /// (<see cref="SmbIoFailures.ReceiveFailed" />).
    /// </returns>
    /// <exception cref="OperationCanceledException">
    /// <paramref name="cancellationToken" /> was cancelled.
    /// </exception>
    public async ValueTask<SmbReceivedMessage> ReceiveAsync(CancellationToken cancellationToken)
    {
        int got = 0;
        while (true)
        {
            int read;
            try
            {
                read = await connection.ReadAsync(buffer.AsMemory(got), cancellationToken).ConfigureAwait(false);
            }
            catch (IOException exception)
            {
                return SmbIoFailures.ReceiveFailed(exception);
            }

            // A read of zero is the server closing: the message can never be completed.
            if (read == 0)
            {
                return SmbReceivedMessage.Failed(SmbMessages.ReceiveFailed);
            }

            got += read;
            if (got < SmbMessageHeader.NetBiosHeaderLength)
            {
                continue;
            }

            int frameSize = BinaryPrimitives.ReadUInt16BigEndian(buffer.AsSpan(2)) + SmbMessageHeader.NetBiosHeaderLength;
            if (FrameSizeFailure(frameSize) is { } failure)
            {
                return failure;
            }

            if (got >= frameSize)
            {
                return CheckCounts(frameSize, got);
            }
        }
    }

    private static SmbReceivedMessage? FrameSizeFailure(int frameSize) =>
        frameSize > MaxMessageSize ? SmbReceivedMessage.Failed($"too large NetBIOS frame size {frameSize}")
        : frameSize < SmbMessageHeader.Length ? SmbReceivedMessage.Failed($"too small NetBIOS frame size {frameSize}")
        : null;

    private SmbReceivedMessage CheckCounts(int frameSize, int got)
    {
        int messageSize = SmbMessageHeader.Length;
        if (frameSize >= messageSize + 1)
        {
            messageSize += 1 + (buffer[WordCountOffset] * 2);
            if (frameSize >= messageSize + 2)
            {
                messageSize += 2 + BinaryPrimitives.ReadUInt16LittleEndian(buffer.AsSpan(messageSize));
                if (frameSize < messageSize)
                {
                    return SmbReceivedMessage.Failed(SmbMessages.ReceiveFailed);
                }
            }
        }

        byte[] message = buffer.AsSpan(0, got).ToArray();
        (transferLog ?? SmbTransferLog.None).Received(message);
        return SmbReceivedMessage.Received(message);
    }
}
