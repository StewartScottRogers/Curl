using Curl.Conformance.Extended.Harness;

namespace Curl.Conformance.Extended.UnitTests.CurlSurface.Transfer.Memcached;

/// <summary>Answers each command line curl sends with one set reply, for the transfer-surface checks.</summary>
internal sealed class MemcachedReferenceStandIn(string reply) : IReferenceServer
{
    private readonly byte[] bytes = System.Text.Encoding.ASCII.GetBytes(reply);

    public async Task ServeAsync(ReferenceConnection connection, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[256];
        while (await connection.ReadAsync(buffer, cancellationToken) > 0)
        {
            await connection.WriteAsync(bytes, cancellationToken);
        }
    }
}
