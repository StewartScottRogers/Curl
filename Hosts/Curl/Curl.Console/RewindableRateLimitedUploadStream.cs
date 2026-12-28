using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// A <see cref="RateLimitedUploadStream" /> over an upload that cannot seek but can be taken back to its start, as
/// standard input redirected from a file can: with <c>--limit-rate</c> too, curl 8.24.0 sends such an upload whole again
/// after a redirect (measured, STD-619, ADR-1805).
/// </summary>
/// <param name="inner">The upload source.</param>
/// <param name="rewinder"><paramref name="inner" />, which rewinds itself.</param>
/// <param name="bytesPerSecond">The <c>--limit-rate</c>, in bytes per second; at least 1.</param>
/// <param name="timeProvider">The clock the waits are measured and taken on.</param>
internal sealed class RewindableRateLimitedUploadStream(Stream inner, IUploadRewinder rewinder, long bytesPerSecond, TimeProvider timeProvider)
    : RateLimitedUploadStream(inner, bytesPerSecond, timeProvider), IUploadRewinder
{
    /// <inheritdoc />
    public override bool HasBeenRead => rewinder.HasBeenRead;

    /// <inheritdoc />
    public string? RewindToStart() => rewinder.RewindToStart();
}
