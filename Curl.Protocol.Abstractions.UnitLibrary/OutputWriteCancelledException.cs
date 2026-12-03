namespace Curl.Protocol.Abstractions;

/// <summary>
/// The <see cref="OperationCanceledException" /> a transfer's output stream throws when a write is
/// cancelled after the destination already accepted part of it, carrying how many bytes it accepted.
/// </summary>
/// <remarks>
/// A rate-limited output (<c>--limit-rate</c>) writes a large block in pieces and waits between them, so
/// <c>-m</c> passing during a wait ends the write with some pieces already in the file. A handler that
/// counts what it downloaded catches this, adds <see cref="BytesAccepted" /> to its count and lets the
/// cancellation go on: the count in <c>Operation timed out ... with N bytes received</c> then equals the
/// bytes written. Because the type derives from <see cref="OperationCanceledException" />, a handler that
/// only catches that still catches it.
/// </remarks>
public sealed class OutputWriteCancelledException : OperationCanceledException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="OutputWriteCancelledException" /> class.
    /// </summary>
    /// <param name="bytesAccepted">How many bytes of the cancelled write the destination accepted; zero or more.</param>
    /// <param name="cancelled">The cancellation that ended the write; its message and token are kept.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="bytesAccepted" /> is negative.</exception>
    public OutputWriteCancelledException(int bytesAccepted, OperationCanceledException cancelled)
        : base(cancelled.Message, cancelled, cancelled.CancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bytesAccepted);

        BytesAccepted = bytesAccepted;
    }

    /// <summary>Gets how many bytes of the cancelled write the destination accepted before the cancellation; never negative.</summary>
    public int BytesAccepted { get; }
}
