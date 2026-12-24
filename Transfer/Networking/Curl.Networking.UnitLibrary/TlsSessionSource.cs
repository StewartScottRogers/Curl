namespace Curl.Networking;

/// <summary>A completed handshake a later one can resume.</summary>
/// <param name="Stream">The TLS client stream it left.</param>
/// <param name="PeerCertificates">The chain its server proved itself with.</param>
internal sealed record TlsSessionSource(Stream Stream, IReadOnlyList<ReadOnlyMemory<byte>> PeerCertificates)
{
    /// <summary>Gets a value indicating whether its connection has been closed.</summary>
    internal bool IsClosed => !Stream.CanRead;
}
