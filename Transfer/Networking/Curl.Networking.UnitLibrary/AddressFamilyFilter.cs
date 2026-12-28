using System.Net;
using System.Net.Sockets;

namespace Curl.Networking;

/// <summary>
/// Keeps only the addresses of the family <c>-4</c> or <c>-6</c> chose, as curl 8.24.0 does
/// for a host name: a URL or proxy host that is itself an IP address literal is dialled as
/// written whatever the family, on every platform (<c>-6 http://127.0.0.1/</c> connects, measured,
/// BL-500 on Windows, BL-7501 on Linux).
/// </summary>
internal static class AddressFamilyFilter
{
    /// <summary>
    /// Returns the addresses of <paramref name="family" /> among <paramref name="addresses" />, in
    /// order; all of them when <paramref name="family" /> is <see cref="AddressFamily.Unspecified" />,
    /// or when <paramref name="host" /> is an IP address literal.
    /// </summary>
    /// <param name="host">The host the addresses were resolved for.</param>
    /// <param name="addresses">The addresses resolved for it.</param>
    /// <param name="family">The family <c>-4</c> or <c>-6</c> chose, or <see cref="AddressFamily.Unspecified" />.</param>
    /// <returns>The addresses that may be dialled.</returns>
    internal static IReadOnlyList<IPAddress> Dialable(string host, IReadOnlyList<IPAddress> addresses, AddressFamily family) =>
        family == AddressFamily.Unspecified || IPAddress.TryParse(host, out _)
            ? addresses
            : addresses.Where(address => address.AddressFamily == family).ToArray();
}
