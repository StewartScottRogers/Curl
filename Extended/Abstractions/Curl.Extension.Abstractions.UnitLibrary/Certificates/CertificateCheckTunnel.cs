namespace Curl.Extension.Abstractions.Certificates;

/// <summary>
/// The tunnel an option group's connection hook, such as <c>--ssh-jump</c>, carries its transfers through, or the one a proxy
/// opens (ADR-2004), as a certificate check uses it for the lookups it makes itself (ADR-1828): no connection or datagram of a
/// check may leave outside it.
/// </summary>
/// <param name="Connector">Opens TCP connections through the tunnel, or refuses them when it carries none.</param>
/// <param name="DatagramConnector">Opens UDP channels through the tunnel, or refuses them when it carries none.</param>
public sealed record CertificateCheckTunnel(IConnector Connector, IDatagramConnector DatagramConnector)
{
    private const string NotCarriedMessage = "the tunnel does not carry this lookup";

    /// <summary>Gets the tunnel of a check whose lookups the tunnel cannot carry, as before it is open: it refuses every connection and every channel.</summary>
    internal static CertificateCheckTunnel CarryingNothing { get; } = new(new RefusingConnector(), new RefusingDatagramConnector());

    /// <summary>Gives the tunnel that opens its TCP connections with <paramref name="connector" /> and refuses every UDP channel.</summary>
    /// <param name="connector">Opens TCP connections through the tunnel.</param>
    /// <returns>The tunnel.</returns>
    public static CertificateCheckTunnel CarryingStreamsOnly(IConnector connector) => new(connector, CarryingNothing.DatagramConnector);

    private sealed class RefusingConnector : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            ValueTask.FromResult(ConnectResult.Failed(CurlExitCode.CouldntConnect, NotCarriedMessage));
    }

    private sealed class RefusingDatagramConnector : IDatagramConnector
    {
        public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken) =>
            ValueTask.FromResult(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, NotCarriedMessage));
    }
}
