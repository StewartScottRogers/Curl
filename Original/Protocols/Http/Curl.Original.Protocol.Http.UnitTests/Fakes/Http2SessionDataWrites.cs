namespace Curl.Original.Protocol.Http.Fakes;

/// <summary>Sends DATA on an <see cref="Http2Session" /> without a stream that takes the frames arriving meanwhile.</summary>
internal static class Http2SessionDataWrites
{
    /// <summary>Puts DATA in line and waits until it is out.</summary>
    /// <param name="session">The session.</param>
    /// <param name="streamId">The stream.</param>
    /// <param name="data">The bytes to send.</param>
    /// <param name="isEndStream">Whether the last byte ends the stream.</param>
    /// <param name="cancellationToken">Ends the wait, not the write.</param>
    /// <returns>How many bytes went out.</returns>
    internal static async ValueTask<int> WriteDataAsync(this Http2Session session, int streamId, ReadOnlyMemory<byte> data, bool isEndStream, CancellationToken cancellationToken)
    {
        Http2QueuedData queued = await session.QueueDataAsync(streamId, data, isEndStream, cancellationToken);
        await session.WaitForWriteAsync(queued.GoneOut, cancellationToken);
        return queued.Length;
    }
}
