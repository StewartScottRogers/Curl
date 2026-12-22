namespace Curl.Http2;

/// <summary>
/// Thrown when the peer's GOAWAY leaves an open stream unprocessed (RFC 9113 section 6.8), or carries an error code while
/// a stream it covers has no response head yet or no stream is open. Only the second ends the connection
/// (<see cref="EndsConnection" />): after the first, the streams the GOAWAY covers are read to their end.
/// </summary>
public sealed class Http2GoAwayException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Http2GoAwayException" /> class.
    /// </summary>
    /// <param name="goAway">The GOAWAY the peer sent.</param>
    /// <param name="endsConnection">Whether it ends every stream of the connection (<see cref="EndsConnection" />).</param>
    public Http2GoAwayException(Http2GoAwayPayload goAway, bool endsConnection)
        : base($"HTTP/2 GOAWAY from the peer: {goAway.ErrorCode}, last stream {goAway.LastStreamId}.")
    {
        GoAway = goAway;
        EndsConnection = endsConnection;
    }

    /// <summary>Gets the GOAWAY the peer sent.</summary>
    public Http2GoAwayPayload GoAway { get; }

    /// <summary>
    /// Gets whether the GOAWAY ends every stream of the connection; otherwise it ends only the streams above its last
    /// stream ID, and the connection can still be read for the others (STD-522).
    /// </summary>
    public bool EndsConnection { get; }
}
