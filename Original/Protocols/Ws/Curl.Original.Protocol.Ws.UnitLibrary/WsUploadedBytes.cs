namespace Curl.Original.Protocol.Ws;

/// <summary>
/// The upload bytes a WebSocket transfer has sent so far. The upload senders add to it as each send completes, so a send
/// that fails partway leaves the count of what went out before it, which <c>%{size_upload}</c> reports (BL-6680).
/// </summary>
internal sealed class WsUploadedBytes
{
    /// <summary>Gets the bytes sent so far.</summary>
    internal long Count { get; private set; }

    /// <summary>Counts <paramref name="bytes" /> more as sent.</summary>
    /// <param name="bytes">The bytes whose send completed.</param>
    internal void Add(long bytes) => Count += bytes;
}
