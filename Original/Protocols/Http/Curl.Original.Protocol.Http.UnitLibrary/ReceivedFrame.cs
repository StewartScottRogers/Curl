using Curl.Http2;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// What an <see cref="Http2Session" /> hands one of its streams (BL-717): a DATA frame or a
/// completed header block with its decoded fields, the peer's reset of the stream, the peer's
/// GOAWAY that leaves the stream unprocessed (STD-522), or what its transfer fails with when another stream
/// read what failed the whole connection (BL-7236).
/// </summary>
/// <param name="Frame">The frame, or <see langword="null" /> for a reset, a GOAWAY or a failure.</param>
/// <param name="Fields">The decoded header block of a HEADERS frame, else <see langword="null" />.</param>
/// <param name="Reset">The peer's reset of the stream, else <see langword="null" />.</param>
/// <param name="GoAway">The peer's GOAWAY that leaves the stream unprocessed, else <see langword="null" />.</param>
/// <param name="ConnectionFailure">What the stream's transfer fails with for the connection's failure, else <see langword="null" />.</param>
internal sealed record ReceivedFrame(Http2StreamFrame? Frame, IReadOnlyList<HeaderField>? Fields, Http2StreamResetException? Reset, Http2GoAwayException? GoAway, HttpTransferException? ConnectionFailure = null);
