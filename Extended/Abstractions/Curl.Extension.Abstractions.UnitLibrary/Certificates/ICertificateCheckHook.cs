using Curl.Extension.Abstractions.Connection;

namespace Curl.Extension.Abstractions.Certificates;

/// <summary>
/// A check an activated extension adds to a server's certificate chain after curl's own verification
/// accepted it (ADR-1016) - DANE/TLSA, Certificate Transparency, ML-DSA certificates. A check can only
/// refuse a chain: one curl refused never reaches it.
/// </summary>
public interface ICertificateCheckHook
{
    /// <summary>Gets the option that activated the hook.</summary>
    ExtensionOption Option { get; }

    /// <summary>
    /// Hands the check the tunnel the option group's transfers go through, once, before any connection is checked. A check that
    /// makes lookups of its own, as DANE does, makes every one of them through it from then on, and refuses the chain when one
    /// cannot be made (ADR-1828). By default, for a check that opens nothing, it is not used.
    /// </summary>
    /// <param name="tunnel">The tunnel.</param>
    void LookUpThrough(CertificateCheckTunnel tunnel)
    {
    }

    /// <summary>
    /// Hands the check what chooses the proxy for an endpoint, once, before any connection is checked. A check that makes lookups
    /// of its own sends each through the proxy chosen for the server it asks, and refuses the chain when that proxy cannot be used
    /// or does not carry the lookup; it never asks directly instead (ADR-2004). A tunnel it was handed comes first. By default,
    /// for a check that opens nothing, it is not used.
    /// </summary>
    /// <param name="selectProxy">Chooses the proxy.</param>
    void LookUpThroughProxyOf(EndpointProxySelector selectProxy)
    {
    }

    /// <summary>Checks the chain curl accepted.</summary>
    /// <param name="peerCertificates">The DER encoding of every certificate the server sent, its own first.</param>
    /// <param name="host">The host name curl verified the chain against.</param>
    /// <param name="port">The port of the server the checked connection was made to, over TCP or QUIC and whatever port an Alt-Svc entry moved it to, as DANE needs for its TLSA name (RFC 6698 section 3), or <see langword="null" /> when an in-place upgrade's connection was not opened through the checking connector, so its port is unknown (ADR-1141).</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns><see langword="null" /> to let the chain stand, otherwise the message the transfer fails with, as exit 60.</returns>
    ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken);

    /// <summary>
    /// Checks the chain curl accepted from a server whose service <paramref name="transport" /> names (ADR-1695). Only a
    /// check that looks the service up by its transport, as DANE does, tells them apart; by default the transport is ignored.
    /// </summary>
    /// <param name="peerCertificates">The DER encoding of every certificate the server sent, its own first.</param>
    /// <param name="host">The host name curl verified the chain against.</param>
    /// <param name="port">The server's port, or <see langword="null" /> when it is unknown.</param>
    /// <param name="transport">The transport protocol the service is named by.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns><see langword="null" /> to let the chain stand, otherwise the message the transfer fails with, as exit 60.</returns>
    ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, ServerTransport transport, CancellationToken cancellationToken) =>
        RefusalOfAsync(peerCertificates, host, port, cancellationToken);
}
