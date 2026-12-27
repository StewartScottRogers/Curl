using System.Net;
using System.Net.Sockets;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Opens a UDP channel whose local end is bound as <c>--interface</c> and <c>--local-port</c> ask: the one way
/// <see cref="QuicDialer" /> and <see cref="UdpDatagramConnector" /> bind a datagram socket.
/// </summary>
internal static class LocallyBoundUdpChannel
{
    /// <summary>
    /// Opens a channel to <paramref name="serverEndPoint" /> on the address <paramref name="localBinding" /> chooses for
    /// the family dialled and the first free port of its range, as libcurl's <c>bindlocal</c> binds a UDP socket, writing
    /// the TCP path's <c>-v</c> bind lines to <paramref name="events" /> (BL-1078). An <c>--interface</c> name is bound as
    /// a device first, as <see cref="LocalBindingTcpDialer" /> binds TCP's (BL-1077).
    /// </summary>
    /// <param name="channelOpener">Opens the socket.</param>
    /// <param name="localBinding">Chooses the local address, and holds the ports.</param>
    /// <param name="serverEndPoint">The address the datagrams go to.</param>
    /// <param name="events">Where the <c>-v</c> lines go.</param>
    /// <param name="cancellationToken">Cancels the open.</param>
    /// <returns>The open channel.</returns>
    /// <exception cref="LocalBindException">The local end cannot be bound.</exception>
    /// <exception cref="SocketException">No socket can be opened.</exception>
    public static async ValueTask<IDatagramChannel> OpenAsync(
        IUdpChannelOpener channelOpener,
        LocalBindingAddressChooser localBinding,
        IPEndPoint serverEndPoint,
        ITransferEvents events,
        CancellationToken cancellationToken)
    {
        var binding = localBinding.Binding;
        if ((binding.InterfaceName ?? binding.DeviceName) is { } deviceName)
        {
            return await channelOpener.OpenFromDeviceAsync(
                serverEndPoint,
                deviceName,
                bindsAddressAfterDevice: binding.InterfaceName is null,
                token => ChooseLocalEndAsync(localBinding, serverEndPoint.AddressFamily, events, token),
                binding.PortCount,
                events,
                cancellationToken).ConfigureAwait(false);
        }

        var localEndPoint = await ChooseLocalEndAsync(localBinding, serverEndPoint.AddressFamily, events, cancellationToken).ConfigureAwait(false);
        return channelOpener.OpenFrom(serverEndPoint, localEndPoint, binding.PortCount, events);
    }

    private static async ValueTask<IPEndPoint> ChooseLocalEndAsync(LocalBindingAddressChooser localBinding, AddressFamily family, ITransferEvents events, CancellationToken cancellationToken)
    {
        var localAddress = await localBinding.ChooseAsync(family, events, cancellationToken).ConfigureAwait(false);
        return new IPEndPoint(localAddress, localBinding.Binding.FirstPort);
    }
}
