namespace Curl.Protocol.Abstractions;

/// <summary>
/// An output that normally splits a write (<c>--limit-rate</c>'s output does) and can be asked
/// to take one whole.
/// </summary>
public interface IUnsplitWriteStream
{
    /// <summary>
    /// Writes <paramref name="buffer" /> as one write, then waits for whatever the output holds
    /// a write of that length back.
    /// </summary>
    /// <param name="buffer">The bytes to write.</param>
    /// <param name="cancellationToken">Cancels the write or the wait after it.</param>
    /// <returns>The write and its wait.</returns>
    ValueTask WriteUnsplitAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken);
}
