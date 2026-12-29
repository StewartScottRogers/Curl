using System.Net;
using System.Net.Sockets;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.UnitTests.Transport;

/// <summary>A collector behind both of curl's connectors that records what it is sent, or fails as it is told to.</summary>
internal sealed class FakeSyslogNetwork : IDatagramConnector, IConnector
{
    public DatagramOpenResult? DatagramFailure { get; set; }

    public ConnectResult? ConnectFailure { get; set; }

    public Exception? SendFailure { get; set; }

    public IOException? CloseFailure { get; set; }

    public List<string> Datagrams { get; } = [];

    public MemoryStream Stream { get; } = new();

    public string StreamText => Encoding.UTF8.GetString(Stream.ToArray());

    public List<string> Actions { get; } = [];

    /// <summary>Gets the connection a TLS connect gives, in place of the clear-text one.</summary>
    public IConnection? SecureConnection { get; set; }

    public ConnectTarget? Target { get; private set; }

    public ProxyEndpoint? ConnectProxy { get; private set; }

    public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken)
    {
        Actions.Add($"udp {host}:{port}");
        return ValueTask.FromResult(DatagramFailure ?? DatagramOpenResult.Opened(new Channel(this)));
    }

    public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        Actions.Add($"tcp {target.Host}:{target.Port}");
        ConnectProxy = target.Proxy;
        Target = target;
        IConnection connection = target.UseTls && SecureConnection is { } secure ? secure : new Connection(this);
        return ValueTask.FromResult(ConnectFailure ?? ConnectResult.Connected(connection));
    }

    public ValueTask<DatagramOpenResult> OpenUdpTunnelAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        Actions.Add($"tunnel {target.Host}:{target.Port}");
        ConnectProxy = target.Proxy;
        return ValueTask.FromResult(DatagramOpenResult.Opened(new Channel(this)));
    }

    private void Fail()
    {
        if (SendFailure is not null)
        {
            throw SendFailure;
        }
    }

    private sealed class Channel(FakeSyslogNetwork network) : IDatagramChannel
    {
        public EndPoint ServerEndPoint { get; } = new IPEndPoint(IPAddress.Loopback, 514);

        public ValueTask SendAsync(ReadOnlyMemory<byte> datagram, EndPoint destination, CancellationToken cancellationToken)
        {
            network.Fail();
            network.Datagrams.Add(Encoding.UTF8.GetString(datagram.Span));
            return ValueTask.CompletedTask;
        }

        public ValueTask<DatagramReceived> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
            throw new SocketException((int)SocketError.OperationNotSupported);

        public ValueTask DisposeAsync()
        {
            network.Actions.Add("dispose");
            return ValueTask.CompletedTask;
        }
    }

    private sealed class Connection(FakeSyslogNetwork network) : IConnection
    {
        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => ValueTask.FromResult(0);

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            network.Fail();
            network.Stream.Write(buffer.Span);
            return ValueTask.CompletedTask;
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask ShutDownSendingAsync(CancellationToken cancellationToken)
        {
            network.Actions.Add("shutdown");
            return network.CloseFailure is null ? ValueTask.CompletedTask : throw network.CloseFailure;
        }

        public ValueTask DisposeAsync()
        {
            network.Actions.Add("dispose");
            return ValueTask.CompletedTask;
        }
    }
}
