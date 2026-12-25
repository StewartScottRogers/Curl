namespace Curl.Networking;

/// <summary>A completed handshake a later one can resume.</summary>
/// <param name="Stream">The TLS client stream it left.</param>
/// <param name="PeerCertificates">The chain its server proved itself with.</param>
internal sealed record TlsSessionSource(Stream Stream, IReadOnlyList<ReadOnlyMemory<byte>> PeerCertificates)
{
    /// <summary>Gets OpenSSL's <c>X509_V_</c> code for the certificate of the full handshake behind it; zero when it verified.</summary>
    internal uint VerifyResult { get; init; }

    /// <summary>Gets the certificate the server proved itself with in that handshake; <see langword="null" /> for a suite without certificates.</summary>
    internal byte[]? ServerCertificate { get; init; }

    /// <summary>Gets that handshake's key exchange group below TLS 1.3, where a resumed one has none.</summary>
    internal ushort? NegotiatedGroup { get; init; }

    /// <summary>Gets a value indicating whether its connection has been closed.</summary>
    internal bool IsClosed => !Stream.CanRead;
}
