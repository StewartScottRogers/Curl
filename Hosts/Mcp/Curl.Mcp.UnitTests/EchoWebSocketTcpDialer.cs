using System.Net;
using System.Security.Cryptography;
using System.Text;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Mcp;

/// <summary>
/// Dials every TCP connection into an in-memory WebSocket echo server (RFC 6455), so a transfer runs the opening
/// handshake and the frames without a socket: the server accepts any key, answers each masked text frame with the same text
/// unmasked, and answers a close frame with its own.
/// </summary>
internal sealed class EchoWebSocketTcpDialer : ITcpDialer
{
    private const string AcceptGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";

    /// <summary>Gets the text of every message the server received, in order.</summary>
    public List<string> ReceivedTexts { get; } = [];

    public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken) =>
        ValueTask.FromResult(new DialedTcpConnection(new EchoConnection(ReceivedTexts, endPoint), new IPEndPoint(IPAddress.Loopback, 0)));

    public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
        DialAsync(endPoint, cancellationToken);

    public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
        throw new IOException("The echo server has no Unix socket.");

    private sealed class EchoConnection(List<string> receivedTexts, EndPoint remote) : IConnection
    {
        private readonly Queue<byte[]> replies = new();

        private readonly List<byte> received = [];

        private TaskCompletionSource replied = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private bool hasUpgraded;

        private bool hasClosed;

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => remote;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            while (true)
            {
                Task waiting;
                lock (replies)
                {
                    if (replies.TryDequeue(out byte[]? reply))
                    {
                        reply.CopyTo(buffer);
                        return reply.Length;
                    }

                    if (hasClosed)
                    {
                        return 0;
                    }

                    waiting = replied.Task;
                }

                await waiting.WaitAsync(cancellationToken);
            }
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            lock (replies)
            {
                received.AddRange(buffer.ToArray());
                while (hasUpgraded ? TakeFrame() : TakeHandshake())
                {
                }

                TaskCompletionSource signalled = replied;
                replied = new(TaskCreationOptions.RunContinuationsAsynchronously);
                signalled.SetResult();
            }

            return ValueTask.CompletedTask;
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        private bool TakeHandshake()
        {
            string request = Encoding.ASCII.GetString([.. received]);
            if (!request.Contains("\r\n\r\n", StringComparison.Ordinal))
            {
                return false;
            }

            string key = request.Split("\r\n").Single(line => line.StartsWith("Sec-WebSocket-Key:", StringComparison.OrdinalIgnoreCase))["Sec-WebSocket-Key:".Length..].Trim();
            string accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + AcceptGuid)));
            replies.Enqueue(Encoding.ASCII.GetBytes($"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {accept}\r\n\r\n"));
            received.Clear();
            hasUpgraded = true;
            return false;
        }

        // A client frame is masked and short here: two header bytes, four mask bytes, then at most 125 payload bytes.
        private bool TakeFrame()
        {
            if (received.Count < 6 || received.Count < 6 + (received[1] & 0x7F))
            {
                return false;
            }

            int length = received[1] & 0x7F;
            byte[] payload = new byte[length];
            for (int index = 0; index < length; index++)
            {
                payload[index] = (byte)(received[6 + index] ^ received[2 + (index % 4)]);
            }

            int opcode = received[0] & 0x0F;
            received.RemoveRange(0, 6 + length);
            if (opcode == 0x8)
            {
                replies.Enqueue([0x88, 0x02, 0x03, 0xE8]);
                hasClosed = true;
            }
            else
            {
                receivedTexts.Add(Encoding.UTF8.GetString(payload));
                replies.Enqueue([0x81, (byte)length, .. payload]);
            }

            return true;
        }
    }
}
