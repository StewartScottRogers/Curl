using System.Net;
using System.Text;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Mcp;

/// <summary>
/// Dials every TCP connection into an in-memory HTTP server that answers the n-th connection with the n-th scripted
/// response as soon as the request's header block has arrived, so a transfer that makes several requests runs without a socket.
/// </summary>
/// <param name="responses">The raw HTTP responses, one per connection, in order.</param>
internal sealed class ScriptedHttpTcpDialer(params string[] responses) : ITcpDialer
{
    private int dialed;

    /// <summary>Gets how many connections were dialed.</summary>
    public int DialedCount => dialed;

    public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken)
    {
        int index = Interlocked.Increment(ref dialed) - 1;
        return ValueTask.FromResult(new DialedTcpConnection(new ScriptedConnection(responses[index], endPoint), new IPEndPoint(IPAddress.Loopback, 0)));
    }

    public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
        DialAsync(endPoint, cancellationToken);

    public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
        throw new IOException("The scripted server has no Unix socket.");

    private sealed class ScriptedConnection(string response, EndPoint remote) : IConnection
    {
        private readonly TaskCompletionSource requested = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private readonly StringBuilder request = new();

        private byte[]? pending = Encoding.ASCII.GetBytes(response);

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => remote;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            await requested.Task.WaitAsync(cancellationToken);
            byte[]? reply = Interlocked.Exchange(ref pending, null);
            if (reply is null)
            {
                return 0;
            }

            reply.CopyTo(buffer);
            return reply.Length;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            request.Append(Encoding.ASCII.GetString(buffer.Span));
            if (request.ToString().Contains("\r\n\r\n", StringComparison.Ordinal))
            {
                requested.TrySetResult();
            }

            return ValueTask.CompletedTask;
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
