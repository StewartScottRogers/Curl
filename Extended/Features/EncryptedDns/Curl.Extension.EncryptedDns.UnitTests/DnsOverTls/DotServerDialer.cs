using System.Net;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Curl.Conformance;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.EncryptedDns.DnsOverTls;

/// <summary>
/// Dials an in-memory DNS-over-TLS server that answers each connection's queries and counts the bytes it was sent,
/// directly or as the far end of a stand-in proxy's tunnel, and records every address dialled.
/// </summary>
/// <param name="certificate">The server's certificate.</param>
internal sealed class DotServerDialer(X509Certificate2 certificate) : ITcpDialer
{
    /// <summary>Gets, for each connection, the number of bytes the server was sent over TLS.</summary>
    public List<Task<int>> Served { get; } = [];

    /// <summary>Gets every address dialled, in order.</summary>
    public List<IPEndPoint> Dialled { get; } = [];

    /// <summary>
    /// Gets what a proxy does on a connection before the server's TLS starts, giving what it was asked to connect to;
    /// <see langword="null" /> when the server is dialled directly.
    /// </summary>
    public Func<Stream, Task<string>>? OpenTunnel { get; init; }

    /// <summary>Gets what each tunnel was asked to connect to.</summary>
    public List<string> Tunnels { get; } = [];

    public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken)
    {
        Dialled.Add(endPoint);
        (InMemoryDuplexStream client, InMemoryDuplexStream server) = InMemoryDuplexStream.CreatePair();
        Served.Add(Task.Run(() => AnswerAsync(server), CancellationToken.None));
        IPEndPoint local = new(IPAddress.Loopback, 50000);
        return ValueTask.FromResult(new DialedTcpConnection(new StreamConnection(client, endPoint, local), local));
    }

    public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
        DialAsync(endPoint, cancellationToken);

    public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
        throw new AssertFailedException("No Unix socket is dialled.");

    /// <summary>Grants a SOCKS5 CONNECT (RFC 1928) and gives its destination, a host name or IPv4 address, as <c>host:port</c>.</summary>
    /// <param name="transport">The proxy's end of the connection.</param>
    /// <returns>The destination.</returns>
    public static async Task<string> OpenSocks5TunnelAsync(Stream transport)
    {
        byte[] greeting = await ReadAsync(transport, 2);
        _ = await ReadAsync(transport, greeting[1]);
        await transport.WriteAsync((byte[])[5, 0]);
        byte[] request = await ReadAsync(transport, 4);
        byte[] address = await ReadAsync(transport, request[3] == 3 ? (await ReadAsync(transport, 1))[0] : 4);
        byte[] port = await ReadAsync(transport, 2);
        await transport.WriteAsync((byte[])[5, 0, 0, 1, 0, 0, 0, 0, 0, 0]);
        string host = request[3] == 3 ? Encoding.ASCII.GetString(address) : new IPAddress(address).ToString();
        return $"{host}:{(port[0] << 8) | port[1]}";
    }

    /// <summary>Grants an HTTP CONNECT and gives its request line.</summary>
    /// <param name="transport">The proxy's end of the connection.</param>
    /// <returns>The request line.</returns>
    public static async Task<string> OpenHttpTunnelAsync(Stream transport)
    {
        StringBuilder head = new();
        while (!head.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
        {
            head.Append((char)(await ReadAsync(transport, 1))[0]);
        }

        await transport.WriteAsync("HTTP/1.1 200 Connection established\r\n\r\n"u8.ToArray());
        return head.ToString().Split("\r\n")[0];
    }

    private static async Task<byte[]> ReadAsync(Stream transport, int count)
    {
        byte[] bytes = new byte[count];
        await transport.ReadExactlyAsync(bytes);
        return bytes;
    }

    // Waits for a query, then answers AAAA with no address and A with 192.0.2.1.
    private async Task<int> AnswerAsync(InMemoryDuplexStream transport)
    {
        await using SslStream tls = new(transport);
        try
        {
            if (OpenTunnel is not null)
            {
                Tunnels.Add(await OpenTunnel(transport));
            }

            await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = certificate });
            int received = await tls.ReadAsync(new byte[1024]);
            if (received > 0)
            {
                byte[] aaaa = [0x00, 0x02, 0x81, 0x80, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00];
                byte[] a = [0x00, 0x01, 0x81, 0x80, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00,
                    0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00, 0x00, 0x3C, 0x00, 0x04, 192, 0, 2, 1];
                await tls.WriteAsync((byte[])[0, (byte)aaaa.Length, .. aaaa, 0, (byte)a.Length, .. a]);
            }

            return received;
        }
        catch (Exception failure) when (failure is AuthenticationException or IOException)
        {
            return 0;
        }
    }
}
