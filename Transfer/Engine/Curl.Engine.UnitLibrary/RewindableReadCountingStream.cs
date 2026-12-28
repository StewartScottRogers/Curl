using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>A <see cref="ReadCountingStream" /> over an upload that can be put back to its start.</summary>
/// <param name="inner">The upload.</param>
/// <param name="rewinder">The same upload, as the thing that rewinds it.</param>
internal sealed class RewindableReadCountingStream(Stream inner, IUploadRewinder rewinder) : ReadCountingStream(inner), IUploadRewinder
{
    /// <inheritdoc />
    public override bool HasBeenRead => rewinder.HasBeenRead;

    /// <inheritdoc />
    public string? RewindToStart() => rewinder.RewindToStart();
}
