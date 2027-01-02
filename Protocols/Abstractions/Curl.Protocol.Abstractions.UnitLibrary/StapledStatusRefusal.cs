namespace Curl.Protocol.Abstractions;

/// <summary>
/// Judges the OCSP response a server stapled to its certificate, as <c>--cert-status</c> does (ADR-2061), for a handler that runs
/// the handshake itself.
/// </summary>
/// <param name="certificates">The DER certificates the server sent, its own first.</param>
/// <param name="targetHost">The host name the certificate was checked against.</param>
/// <param name="ocspResponse">The DER response, or <see langword="null" /> when the server stapled none.</param>
/// <returns>curl's message for the refusal, exit 91, or <see langword="null" /> when the response vouches for the certificate.</returns>
public delegate string? StapledStatusRefusal(IReadOnlyList<byte[]> certificates, string targetHost, byte[]? ocspResponse);
