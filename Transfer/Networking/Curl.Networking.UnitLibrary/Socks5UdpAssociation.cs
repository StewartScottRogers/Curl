using System.Net;

namespace Curl.Networking;

/// <summary>
/// A UDP association a SOCKS5 proxy granted (RFC 1928 section 7): the header every datagram to the destination carries,
/// and the relay the datagrams go to.
/// </summary>
/// <param name="DatagramHeader">
/// <c>RSV</c> (two zero bytes), <c>FRAG</c> 0, then the destination's <c>ATYP</c>, <c>DST.ADDR</c> and <c>DST.PORT</c>.
/// </param>
/// <param name="Relay">The address and port the proxy's reply bound for the relay; an unspecified address means the proxy's own.</param>
internal sealed record Socks5UdpAssociation(byte[] DatagramHeader, IPEndPoint Relay);
