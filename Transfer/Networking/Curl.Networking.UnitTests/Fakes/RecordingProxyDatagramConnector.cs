using System.Net;

using Curl.Protocol.Abstractions;

namespace Curl.Networking.Fakes;

/// <summary>
/// An <see cref="IProxyDatagramConnector" /> that records the host and port each open names and hands back a
/// channel from <see cref="QuicServerChannelOpener" /> (to the loopback address at that port), or refuses.
/// </summary>
/// <param name="channels">Opens the channel to the in-memory server.</param>
internal sealed class RecordingProxyDatagramConnector(QuicServerChannelOpener channels) : IProxyDatagramConnector
{
    /// <inheritdoc />
    public bool ProxyResolvesHostNames { get; init; } = true;

    /// <summary>Gets the failure every open returns, or <see langword="null" /> to open.</summary>
    public DatagramOpenResult? Refusal { get; init; }

    /// <summary>Gets each <c>host:port</c> an open named, in order.</summary>
    public List<string> Opened { get; } = [];

    /// <inheritdoc />
    public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken)
    {
        Opened.Add($"{host}:{port}");
        return ValueTask.FromResult(Refusal ?? DatagramOpenResult.Opened(channels.Open(new IPEndPoint(IPAddress.Loopback, port))));
    }
}
