using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.Dane.Lookup;

/// <summary>A resolver that answers every host with the loopback address.</summary>
internal sealed class LoopbackResolver : IDnsResolver
{
    public ValueTask<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) =>
        ValueTask.FromResult<IReadOnlyList<IPAddress>>([IPAddress.Loopback]);
}
