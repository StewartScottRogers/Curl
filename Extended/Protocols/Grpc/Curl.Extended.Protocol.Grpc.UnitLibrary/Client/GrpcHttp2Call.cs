using Curl.Extended.Protocol.Grpc.Wire;
using Curl.Http2;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Grpc.Client;

/// <summary>
/// Makes one gRPC call on its own stream of an HTTP/2 connection (PROTOCOL-HTTP2.md "Requests" and "Responses"): sends the
/// Request-Headers and one Length-Prefixed-Message ending the stream, and reads the Response-Headers, every
/// Length-Prefixed-Message and the Trailers, or a Trailers-Only response.
/// </summary>
internal static class GrpcHttp2Call
{
    /// <summary>Makes the call.</summary>
    /// <param name="session">The HTTP/2 connection the call opens its stream on; the caller owns it.</param>
    /// <param name="headers">The Request-Headers, names lower case, pseudo-headers first.</param>
    /// <param name="message">The request message's binary form.</param>
    /// <param name="onMessage">Takes each response message as soon as it is decoded, before the next frame is read.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The response's status and head report; the messages went to <paramref name="onMessage" />.</returns>
    /// <remarks>
    /// The two directions of the stream run together: the request is sent as the flow-control windows allow, and response
    /// frames that come before it is all sent are read as they come. Only the response's status ends the sending.
    /// </remarks>
    /// <exception cref="GrpcWireException">The response breaks PROTOCOL-HTTP2.md.</exception>
    /// <exception cref="GrpcClientException">The server closed the connection before the call ended (exit 16).</exception>
    public static async Task<GrpcCallResult> RunAsync(GrpcHttp2Session session, IReadOnlyList<KeyValuePair<string, string>> headers, byte[] message, Func<GrpcMessage, ValueTask> onMessage, CancellationToken cancellationToken)
    {
        int streamId = await session.OpenStreamAsync(headers, cancellationToken).ConfigureAwait(false);
        Http2Connection connection = session.Connection;
        ReadOnlyMemory<byte> unsent = LengthPrefixedMessage.Frame(message, isCompressed: false);
        var response = new ResponseReader(session.Decoder);
        int delivered = 0;
        while (!connection.IsClosedByPeer)
        {
            unsent = await SendWithinWindowAsync(connection, streamId, unsent, cancellationToken).ConfigureAwait(false);

            // One frame at a time, so a WINDOW_UPDATE lets the rest of the request go before any response frame.
            if (await connection.ReadFrameAsync(cancellationToken).ConfigureAwait(false) is not { } frame)
            {
                continue;
            }

            GrpcStatus? status = response.Read(frame);
            for (; delivered < response.Messages.Count; delivered++)
            {
                await onMessage(response.Messages[delivered]).ConfigureAwait(false);
            }

            if (status is { } ended)
            {
                return new GrpcCallResult(ended, response.Report);
            }
        }

        throw new GrpcClientException(Curl.Protocol.Abstractions.CurlExitCode.Http2, "The server closed the HTTP/2 connection before the gRPC call ended");
    }

    /// <summary>Sends as much of the framed message as the windows allow, ending the stream with its last byte.</summary>
    /// <returns>What is still to be sent; empty once the stream has been ended.</returns>
    private static async Task<ReadOnlyMemory<byte>> SendWithinWindowAsync(Http2Connection connection, int streamId, ReadOnlyMemory<byte> unsent, CancellationToken cancellationToken) =>
        unsent.IsEmpty
            ? unsent
            : unsent[await connection.WriteDataAsync(streamId, unsent, isEndStream: true, cancellationToken).ConfigureAwait(false)..];

    /// <summary>Reads one response's stream frames in order: the Response-Headers, the messages and the Trailers.</summary>
    /// <param name="decoder">The connection's HPACK decoder.</param>
    internal sealed class ResponseReader(HpackDecoder decoder)
    {
        private readonly LengthPrefixedMessageReader reader = new();
        private bool isHeadRead;

        /// <summary>Gets the messages read so far.</summary>
        public List<GrpcMessage> Messages { get; } = [];

        /// <summary>Gets what <c>-w</c> reports about the response head, or an empty report before it is read.</summary>
        public TransferReport Report { get; private set; } = new();

        /// <summary>Reads one frame; gives the call's status when the frame ended it, otherwise <see langword="null" />.</summary>
        public GrpcStatus? Read(Http2StreamFrame frame)
        {
            GrpcStatus? status = frame.Type == Http2FrameType.Headers ? ReadHeaders(frame) : ReadMessages(frame);
            if (status is null && frame.IsEndStream)
            {
                throw new GrpcWireException("A gRPC response ended without trailers.");
            }

            return status;
        }

        private GrpcStatus? ReadHeaders(Http2StreamFrame frame)
        {
            IReadOnlyList<KeyValuePair<string, string>> fields = [.. decoder.Decode(frame.Content.Span).Select(static field => new KeyValuePair<string, string>(field.Name, field.Value))];
            if (isHeadRead)
            {
                reader.Complete();
                return GrpcResponseHeaders.ReadTrailers(fields);
            }

            isHeadRead = true;
            GrpcResponseHead head = GrpcResponseHeaders.ReadHeaders(fields);
            Report = ReportOf(head.HttpStatus, fields);
            return head.FinalStatus;
        }

        // Sized as curl counts an HTTP/2 head: the status line "HTTP/2 200 ", each field as "name: value", then an empty line, all CRLF-ended (ADR-1260).
        private static TransferReport ReportOf(int httpStatus, IReadOnlyList<KeyValuePair<string, string>> fields)
        {
            KeyValuePair<string, string>[] headers = [.. fields.Where(static field => !field.Key.StartsWith(':'))];
            long size = $"HTTP/2 {httpStatus} \r\n".Length + 2 + headers.Sum(static field => field.Key.Length + field.Value.Length + 4);
            string? contentType = fields.FirstOrDefault(static field => field.Key == "content-type").Value;
            return new TransferReport { ResponseCode = httpStatus, HttpVersion = new Version(2, 0), ContentType = contentType, HeaderSize = size, ResponseHeaders = headers };
        }

        private GrpcStatus? ReadMessages(Http2StreamFrame frame)
        {
            reader.Append(frame.Content.Span);
            while (reader.TryRead(out GrpcMessage? message))
            {
                Messages.Add(message);
            }

            return null;
        }
    }
}
