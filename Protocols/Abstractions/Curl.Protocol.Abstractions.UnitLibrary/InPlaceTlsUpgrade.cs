namespace Curl.Protocol.Abstractions;

/// <summary>
/// The TLS a protocol put on a connection it opened in plaintext, such as FTP's <c>AUTH TLS</c>, which a session keeps
/// with the connection so the next transfer carries on in it (ADR-1715).
/// </summary>
/// <param name="Connection">The secured connection, which the next transfer talks on in place of the plaintext one.</param>
/// <param name="PeerCertificates">The DER certificates the handshake reported, the server's own first; empty when it reported none.</param>
public sealed record InPlaceTlsUpgrade(IConnection Connection, IReadOnlyList<ReadOnlyMemory<byte>> PeerCertificates);
