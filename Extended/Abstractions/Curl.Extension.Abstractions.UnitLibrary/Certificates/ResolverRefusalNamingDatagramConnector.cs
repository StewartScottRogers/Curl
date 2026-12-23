namespace Curl.Extension.Abstractions.Certificates;

/// <summary>
/// Opens datagram channels through curl's connector and names the option whose certificate check refused the DNS
/// resolver's own server when that left the host unresolved (ADR-1703), as <see cref="CertificateCheckingConnector" /> does
/// for a TCP connect. A datagram channel has no certificate of its own to check.
/// </summary>
/// <param name="inner">curl's datagram connector.</param>
internal sealed class ResolverRefusalNamingDatagramConnector(IDatagramConnector inner) : IDatagramConnector
{
    /// <inheritdoc />
    public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken) =>
        ResolverCertificateRefusal.NamedInFailureOfAsync(
            () => inner.OpenAsync(host, port, cancellationToken),
            result => (result.ExitCode, result.ErrorMessage),
            (result, message) => result.WithErrorMessage(message));
}
