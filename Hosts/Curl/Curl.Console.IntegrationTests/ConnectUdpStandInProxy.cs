using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Curl.Console;

/// <summary>
/// A loopback HTTP proxy that takes one CONNECT-UDP request (RFC 9298), records its head, and either refuses it with
/// <c>403</c> or grants it with <c>101</c> and then answers each <c>DATAGRAM</c> capsule (RFC 9297 section 3.5, context
/// ID 0) with the capsules a responder gives for its payload, so a test stands where a MASQUE proxy and the UDP server
/// behind it would be.
/// </summary>
internal sealed class ConnectUdpStandInProxy : IAsyncDisposable
{
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly Func<byte[], byte[]?>? respond;
    private readonly Task serving;
    private readonly CancellationTokenSource stopping = new();

    /// <summary>Starts the proxy listening on a free loopback port.</summary>
    /// <param name="respond">
    /// Gives the datagram answering a tunnelled one, or <see langword="null" /> for none; <see langword="null" /> refuses
    /// the tunnel with <c>403</c>.
    /// </param>
    public ConnectUdpStandInProxy(Func<byte[], byte[]?>? respond)
    {
        this.respond = respond;
        listener.Start();
        serving = ServeAsync(stopping.Token);
    }

    /// <summary>Gets the port the proxy listens on.</summary>
    public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;

    /// <summary>Gets the head of each request the proxy was sent.</summary>
    public List<string> RequestHeads { get; } = [];

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await stopping.CancelAsync();
        listener.Stop();
        try
        {
            await serving;
        }
        catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException or IOException)
        {
            // The proxy stops mid-accept or mid-read.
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
        var head = await ReadHeadAsync(stream, cancellationToken);
        if (head is null)
        {
            return;
        }

        lock (RequestHeads)
        {
            RequestHeads.Add(head);
        }

        if (respond is null)
        {
            await stream.WriteAsync("HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\n\r\n"u8.ToArray(), cancellationToken);
            return;
        }

        await stream.WriteAsync("HTTP/1.1 101 Switching Protocols\r\nConnection: Upgrade\r\nUpgrade: connect-udp\r\nCapsule-Protocol: ?1\r\n\r\n"u8.ToArray(), cancellationToken);
        while (await ReadDatagramCapsuleAsync(stream, cancellationToken) is { } datagram)
        {
            if (respond(datagram) is { } answer)
            {
                byte[] capsule = [0x00, .. VariableLengthInteger(answer.Length + 1), 0x00, .. answer];
                await stream.WriteAsync(capsule, cancellationToken);
            }
        }
    }

    private static async Task<string?> ReadHeadAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        List<byte> bytes = [];
        var one = new byte[1];
        while (!Encoding.Latin1.GetString([.. bytes]).EndsWith("\r\n\r\n", StringComparison.Ordinal))
        {
            if (await stream.ReadAsync(one, cancellationToken) == 0)
            {
                return null;
            }

            bytes.Add(one[0]);
        }

        return Encoding.Latin1.GetString([.. bytes]);
    }

    // The payload of the next DATAGRAM capsule, its context ID taken off, or null once the client closes.
    private static async Task<byte[]?> ReadDatagramCapsuleAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        if (await ReadVariableLengthIntegerAsync(stream, cancellationToken) is null || await ReadVariableLengthIntegerAsync(stream, cancellationToken) is not { } length)
        {
            return null;
        }

        var value = new byte[length];
        await stream.ReadExactlyAsync(value, cancellationToken);
        return value[1..];
    }

    private static async Task<long?> ReadVariableLengthIntegerAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        var first = new byte[1];
        if (await stream.ReadAsync(first, cancellationToken) == 0)
        {
            return null;
        }

        var rest = new byte[(1 << (first[0] >> 6)) - 1];
        await stream.ReadExactlyAsync(rest, cancellationToken);
        long value = first[0] & 0x3F;
        foreach (var next in rest)
        {
            value = (value << 8) | next;
        }

        return value;
    }

    private static byte[] VariableLengthInteger(int value) =>
        value < 64 ? [(byte)value] : [(byte)(0x40 | (value >> 8)), (byte)value];
}
