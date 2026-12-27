using Curl.Conformance.Extended.Harness;

namespace Curl.Conformance.Extended.UnitTests.CurlSurface.Transfer.Memcached;

/// <summary>Answers each request curl sends with the next of its replies, repeating the last, for the transfer checks.</summary>
internal sealed class MemcachedReferenceStandIn(params string[] replies) : IReferenceServer
{
    public async Task ServeAsync(ReferenceConnection connection, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[256];
        for (int turn = 0; await connection.ReadAsync(buffer, cancellationToken) > 0; turn++)
        {
            byte[] reply = System.Text.Encoding.UTF8.GetBytes(replies[Math.Min(turn, replies.Length - 1)]);
            await connection.WriteAsync(reply, cancellationToken);
        }
    }
}
