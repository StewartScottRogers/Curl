namespace Curl.Http2;

/// <summary>
/// The connection closed part way through a frame's payload. It keeps the part that arrived, since
/// nghttp2 hands a DATA frame's bytes on as they come, so curl writes those of a cut one (STD-569).
/// </summary>
public sealed class Http2TruncatedFrameException : EndOfStreamException
{
    /// <summary>Initializes the failure for a frame cut short.</summary>
    /// <param name="frame">The frame, holding the part of its payload that arrived.</param>
    /// <param name="declaredLength">The payload length the frame's header declares.</param>
    public Http2TruncatedFrameException(Http2Frame frame, int declaredLength)
        : base("The connection closed part way through an HTTP/2 frame.")
    {
        ArgumentNullException.ThrowIfNull(frame);
        Frame = frame;
        DeclaredLength = declaredLength;
    }

    /// <summary>Gets the frame, holding the part of its payload that arrived.</summary>
    public Http2Frame Frame { get; }

    /// <summary>Gets the payload length the frame's header declares.</summary>
    public int DeclaredLength { get; }

    /// <summary>
    /// Gets the data bytes of a cut DATA frame that arrived: the payload without its padding
    /// length byte and without any padding.
    /// </summary>
    public ReadOnlyMemory<byte> DataReceived
    {
        get
        {
            var payload = Frame.Payload;
            if (!Frame.HasFlag(Http2FrameFlags.Padded) || payload.IsEmpty)
            {
                return payload;
            }

            int dataEnd = Math.Clamp(DeclaredLength - payload.Span[0], 1, payload.Length);
            return payload[1..dataEnd];
        }
    }
}
