using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// A read-only view of a <c>-T</c> or <c>-F</c> upload that holds its asynchronous reads at
/// <c>--limit-rate</c> with a <see cref="RateLimitedStream" />, as curl 8.22.0 holds the request
/// body at the same rate it holds the response (<c>CURLOPT_MAX_SEND_SPEED_LARGE</c>): a
/// <c>-F f=@f.txt --limit-rate 10</c> POST sends its head and then 10 body bytes a second
/// (AF-0300, BL-2938, ADR-0745). Seeking, the length and the position pass through to the wrapped
/// stream, so a resend can still rewind it; a synchronous read passes through unlimited, since
/// waiting there would block a thread. It still tells the HTTP handler whether the wrapped stream
/// could be rewound (<see cref="CanRewind" />). The rate's clock starts at the first asynchronous
/// read, not when the stream is built, so the time spent connecting and sending the request head
/// does not shorten the wait before the second body piece: curl 8.22.0 sends a
/// <c>-F a=b --limit-rate 1</c> body's second byte a second or more after its first (AF-0684,
/// BL-4875). The wrapped stream is not owned.
/// </summary>
/// <param name="inner">The upload source.</param>
/// <param name="bytesPerSecond">The <c>--limit-rate</c>, in bytes per second; at least 1.</param>
/// <param name="timeProvider">The clock the waits are measured and taken on.</param>
internal class RateLimitedUploadStream(Stream inner, long bytesPerSecond, TimeProvider timeProvider)
    : Stream, IRewindableUpload
{
    private RateLimitedStream? limiter;

    /// <summary>
    /// Gives the rate-limited view of <paramref name="inner" />: a <see cref="RewindableRateLimitedUploadStream" /> when it
    /// is an <see cref="IUploadRewinder" />, as standard input redirected from a file is, so a resend sends it whole.
    /// </summary>
    /// <param name="inner">The upload source.</param>
    /// <param name="bytesPerSecond">The <c>--limit-rate</c>, in bytes per second; at least 1.</param>
    /// <param name="timeProvider">The clock the waits are measured and taken on.</param>
    /// <returns>The upload stream.</returns>
    internal static RateLimitedUploadStream Over(Stream inner, long bytesPerSecond, TimeProvider timeProvider) =>
        inner is IUploadRewinder rewinder
            ? new RewindableRateLimitedUploadStream(inner, rewinder, bytesPerSecond, timeProvider)
            : new RateLimitedUploadStream(inner, bytesPerSecond, timeProvider);

    /// <summary>
    /// Gets a value indicating whether the wrapped stream could be rewound for a resend: unless it
    /// says itself, as <see cref="StandardInputUploadStream" /> does, that it cannot.
    /// </summary>
    public bool CanRewind => inner is not IRewindableUpload { CanRewind: false };

    /// <inheritdoc />
    public virtual bool HasBeenRead => inner is IRewindableUpload { HasBeenRead: true };

    /// <inheritdoc />
    public bool BlocksWhileRead => inner is IRewindableUpload { BlocksWhileRead: true };

    /// <inheritdoc />
    public bool WaitsInReadThatMaxTimeAborts => inner is IRewindableUpload { WaitsInReadThatMaxTimeAborts: true };

    /// <inheritdoc />
    public override bool CanRead => inner.CanRead;

    /// <inheritdoc />
    public override bool CanSeek => inner.CanSeek;

    /// <inheritdoc />
    public override bool CanWrite => false;

    /// <inheritdoc />
    public override long Length => inner.Length;

    /// <inheritdoc />
    public override long Position
    {
        get => inner.Position;
        set => inner.Position = value;
    }

    /// <inheritdoc />
    /// <remarks>Does nothing; the stream is read-only.</remarks>
    public override void Flush()
    {
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);

    /// <inheritdoc />
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    /// <inheritdoc />
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        (limiter ??= new RateLimitedStream(inner, bytesPerSecond, timeProvider)).ReadAsync(buffer, cancellationToken);

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);

    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Always; the stream is read-only.</exception>
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Always; the stream is read-only.</exception>
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
