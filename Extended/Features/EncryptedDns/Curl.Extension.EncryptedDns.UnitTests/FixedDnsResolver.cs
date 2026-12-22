using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.EncryptedDns;

/// <summary>A resolver that answers an address literal with itself, and every name with one address, counting those look-ups.</summary>
internal sealed class FixedDnsResolver(IPAddress address) : IDnsResolver
{
    public int LookupCount { get; private set; }

    public ValueTask<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken)
    {
        if (IPAddress.TryParse(host, out IPAddress? literal))
        {
            return ValueTask.FromResult<IReadOnlyList<IPAddress>>([literal]);
        }

        LookupCount++;
        return ValueTask.FromResult<IReadOnlyList<IPAddress>>([address]);
    }
}
