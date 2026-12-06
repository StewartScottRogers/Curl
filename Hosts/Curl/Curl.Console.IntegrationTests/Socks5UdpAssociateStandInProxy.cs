using System.Net;
using System.Net.Sockets;

namespace Curl.Console;

/// <summary>
/// A loopback SOCKS5 proxy that takes one UDP ASSOCIATE request (RFC 1928 sections 4 and 6) with no authentication,
/// answers it with a relay on a loopback UDP port, and answers each datagram the relay receives (section 7) with the
/// datagram a responder gives for its payload, behind the same header, so a test stands where a SOCKS5 proxy and the UDP
/// server behind it would be. It records each request's command and the address type and address of each datagram.
/// </summary>
internal sealed class Socks5UdpAssociateStandInProxy : IAsyncDisposable
{
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly UdpClient relay = new(new IPEndPoint(IPAddress.Loopback, 0));
    private readonly Func<byte[], byte[]?> respond;
    private readonly Task serving;
    private readonly CancellationTokenSource stopping = new();

    /// <summary>Starts the proxy listening on a free loopback port.</summary>
    /// <param name="respond">Gives the datagram answering a relayed one, or <see langword="null" /> for none.</param>
    public Socks5UdpAssociateStandInProxy(Func<byte[], byte[]?> respond)
    {
        this.respond = respond;
        listener.Start();
        serving = ServeAsync(stopping.Token);
    }

    /// <summary>Gets the port the proxy listens on.</summary>
    public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;

    /// <summary>Gets the command byte of each request the proxy was sent (3 is UDP ASSOCIATE).</summary>
    public List<byte> Commands { get; } = [];

    /// <summary>Gets the address type and address of each datagram's destination: <c>1 127.0.0.1</c>, <c>3 name</c>.</summary>
    public List<string> DatagramDestinations { get; } = [];

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await stopping.CancelAsync();
        listener.Stop();
        relay.Dispose();
        try
        {
            await serving;
        }
        catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException or IOException)
        {
            // The proxy stops mid-accept, mid-read or mid-receive.
        }

        stopping.Dispose();
    }

    private async Task ServeAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            using var client = await listener.AcceptTcpClientAsync(cancellationToken);
            await ServeConnectionAsync(client.GetStream(), cancellationToken);
        }
    }

    private async Task ServeConnectionAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        var greeting = new byte[2];
        await stream.ReadExactlyAsync(greeting, cancellationToken);
        await stream.ReadExactlyAsync(new byte[greeting[1]], cancellationToken);
        await stream.WriteAsync(new byte[] { 5, 0 }, cancellationToken);

        var request = new byte[5];
        await stream.ReadExactlyAsync(request, cancellationToken);
        await stream.ReadExactlyAsync(new byte[AddressLength(request[3], request[4]) - 1 + 2], cancellationToken);
        lock (Commands)
        {
            Commands.Add(request[1]);
        }

        if (request[1] != 3)
        {
            await stream.WriteAsync(new byte[] { 5, 7, 0, 1, 0, 0, 0, 0, 0, 0 }, cancellationToken);
            return;
        }

        var relayPort = ((IPEndPoint)relay.Client.LocalEndPoint!).Port;
        await stream.WriteAsync(new byte[] { 5, 0, 0, 1, 127, 0, 0, 1, (byte)(relayPort >> 8), (byte)relayPort }, cancellationToken);
        using var association = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var relaying = RelayAsync(association.Token);
        var drained = new byte[64];
        while (await stream.ReadAsync(drained, cancellationToken) > 0)
        {
            // The client sends nothing more; the association ends when it closes the control connection.
        }

        await association.CancelAsync();
        try
        {
            await relaying;
        }
        catch (OperationCanceledException)
        {
            // The client closed the control connection, which ends the association.
        }
    }

    private async Task RelayAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            var received = await relay.ReceiveAsync(cancellationToken);
            var datagram = received.Buffer;
            var headerLength = 4 + AddressLength(datagram[3], datagram[4]) + 2;
            lock (DatagramDestinations)
            {
                DatagramDestinations.Add(datagram[3] == 3
                    ? $"3 {System.Text.Encoding.ASCII.GetString(datagram, 5, datagram[4])}"
                    : $"{datagram[3]} {new IPAddress(datagram.AsSpan(4, headerLength - 6))}");
            }

            if (respond(datagram[headerLength..]) is { } answer)
            {
                await relay.SendAsync((byte[])[.. datagram.AsSpan(0, headerLength), .. answer], received.RemoteEndPoint, cancellationToken);
            }
        }
    }

    // The length of an address of the given type, whose first byte is given: 4, 16, or a host name's length byte and name.
    private static int AddressLength(byte addressType, byte firstByte) => addressType switch
    {
        1 => 4,
        4 => 16,
        _ => 1 + firstByte,
    };
}
