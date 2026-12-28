using System.Net;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// What an <see cref="IDatagramConnector" /> resolved a host to, so the handler can report curl's
/// <c>Host &lt;name&gt;:&lt;port&gt; was resolved.</c> lines: the host and port that were looked up
/// (a <c>--connect-to</c> mapping's, when one matched), the addresses that can be dialled and whether
/// a <c>--resolve</c> entry answered, which curl notes as a hit in its DNS cache.
/// </summary>
/// <param name="Host">The host that was resolved.</param>
/// <param name="Port">The port it was resolved for.</param>
/// <param name="Addresses">The addresses left once <c>-4</c> or <c>-6</c> filtered them, in order.</param>
/// <param name="IsFromDnsCache">Whether curl's DNS cache, which holds the <c>--resolve</c> entries and the hosts already resolved, gave the addresses, not a look-up.</param>
public sealed record DatagramResolution(string Host, int Port, IReadOnlyList<IPAddress> Addresses, bool IsFromDnsCache);
