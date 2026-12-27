namespace Curl.Protocol.Abstractions;

/// <summary>
/// Transfer events that also take the head of each reply an HTTP proxy sends to
/// <c>CONNECT</c>, for the transfer's header output: curl 8.21.0 writes every such head,
/// the status line to the blank line, to <c>-i</c>, <c>-I</c> and <c>-D</c> before the
/// response's own, unless <c>--suppress-connect-headers</c> is given (measured
/// 2026-09-30, BL-613 Notes).
/// </summary>
/// <remarks>
/// The connector looks for this interface on <see cref="ConnectTarget.Events" />;
/// events without it have no header output to write to, and the head goes nowhere. So events that wrap a transfer's own for a
/// connect implement it too and pass each head on with <see cref="PassOnAsync" />; without that, <c>-D</c> loses the heads (BL-7458).
/// </remarks>
public interface IConnectReplyHeadWritingEvents : ITransferEvents
{
    /// <summary>
    /// Writes one complete CONNECT reply head, exactly as received, to the header output.
    /// </summary>
    /// <param name="head">The head's bytes, from its status line to its blank line, line ends included.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes once the head is written.</returns>
    ValueTask WriteConnectReplyHeadAsync(ReadOnlyMemory<byte> head, CancellationToken cancellationToken);

    /// <summary>Passes a head on to <paramref name="events" />, or nowhere when they have no header output.</summary>
    /// <param name="events">The events that a wrapper passes everything on to, or <see langword="null" /> for none.</param>
    /// <param name="head">The head's bytes.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes once the head is written.</returns>
    static ValueTask PassOnAsync(ITransferEvents? events, ReadOnlyMemory<byte> head, CancellationToken cancellationToken) =>
        events is IConnectReplyHeadWritingEvents headOutput
            ? headOutput.WriteConnectReplyHeadAsync(head, cancellationToken)
            : ValueTask.CompletedTask;
}
