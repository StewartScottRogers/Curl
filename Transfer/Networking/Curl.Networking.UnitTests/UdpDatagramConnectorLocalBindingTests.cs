using System.Net;
using System.Net.Sockets;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// <see cref="UdpDatagramConnector.LocalBinding" /> (<c>--interface</c>, <c>--local-port</c>) and
/// <see cref="UdpDatagramConnector.UnixSocket" /> (<c>--unix-socket</c>) on a datagram open (EXT-309, ADR-2006).
/// </summary>
[TestClass]
public sealed class UdpDatagramConnectorLocalBindingTests
{
    private static UdpDatagramConnector Connector(BindingOpener opener, LocalBinding? binding, IReadOnlyList<IPAddress>? interfaceAddresses = null, params IPAddress[] addresses) =>
        new(new FakeDnsResolver(addresses.Length == 0 ? [IPAddress.Loopback] : addresses), TimeProvider.System, endPoint => new FakeDatagramChannel(endPoint))
        {
            LocalBinding = binding,
            BoundChannelOpener = opener,
            NetworkInterfaceLookup = new Interfaces(interfaceAddresses),
            FiltersAddressLiterals = false,
        };

    [TestMethod]
    public async Task OpenAsync_LocalPortRange_BindsItOnTheAnyAddress()
    {
        BindingOpener opener = new();

        DatagramOpenResult result = await Connector(opener, new LocalBinding(null, null, null, 25900, 3)).OpenAsync("collector", 514, CancellationToken.None);

        Assert.IsNotNull(result.Channel, result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { "bind 0.0.0.0:25900+3 to 127.0.0.1:514" }, opener.Opens);
    }

    [TestMethod]
    [DataRow("127.0.0.2", "127.0.0.1", "bind 127.0.0.2:0+1 to 127.0.0.1:514")]
    [DataRow("::1", "::1", "bind [::1]:0+1 to [::1]:514")]
    public async Task OpenAsync_InterfaceAddress_BindsIt(string local, string server, string open)
    {
        BindingOpener opener = new();

        await Connector(opener, new LocalBinding(null, local, null, 0, 1), null, IPAddress.Parse(server)).OpenAsync("collector", 514, CancellationToken.None);

        CollectionAssert.AreEqual(new[] { open }, opener.Opens);
    }

    [TestMethod]
    public async Task OpenAsync_InterfaceName_BindsItAsADevice()
    {
        BindingOpener opener = new();

        await Connector(opener, new LocalBinding("eth0", null, null, 25900, 1), [IPAddress.Parse("10.0.0.5")]).OpenAsync("collector", 514, CancellationToken.None);

        CollectionAssert.AreEqual(new[] { "device eth0 10.0.0.5:25900+1 to 127.0.0.1:514" }, opener.Opens);
    }

    [TestMethod]
    [DataRow(null, null, "nosuchif", CurlExitCode.InterfaceFailed, "Failed binding local connection end")]
    [DataRow(null, "::1", null, CurlExitCode.CouldntConnect, "Could not connect to server")]
    public async Task OpenAsync_LocalEndThatCannotBeBound_FailsWithCurlsExitCode(string? device, string? host, string? name, CurlExitCode exitCode, string words)
    {
        DatagramOpenResult result = await Connector(new(), new LocalBinding(name, host, device, 0, 1)).OpenAsync("collector", 514, CancellationToken.None);

        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.StartsWith("Failed to connect to collector:514 after ", result.ErrorMessage!);
        Assert.EndsWith(words, result.ErrorMessage!);
    }

    [TestMethod]
    public async Task OpenAsync_DeviceNameTooLong_FailsWithExit43()
    {
        LocalBinding binding = new(null, "127.0.0.1", new string('x', LocalBinding.LongestDeviceName + 1), 0, 1);

        DatagramOpenResult result = await Connector(new(), binding).OpenAsync("collector", 514, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.BadFunctionArgument, result.ExitCode, result.ErrorMessage);
    }

    [TestMethod]
    [DataRow(null, 2)]
    [DataRow("::1", 1)]
    public async Task OpenAsync_RefusedFirstAddress_MovesOnOnlyWithoutAnAddressToBind(string? host, int opens)
    {
        BindingOpener opener = new() { Refuses = true };
        UdpDatagramConnector connector = new(new FakeDnsResolver(IPAddress.IPv6Loopback, IPAddress.Loopback), TimeProvider.System, endPoint => new FakeDatagramChannel(endPoint))
        {
            LocalBinding = new LocalBinding(null, host, null, 25900, 1),
            BoundChannelOpener = opener,
            MovesToNextAddressAfterRefusal = true,
        };
        DatagramOpenResult result = await connector.OpenAsync("collector", 514, CancellationToken.None);

        await Assert.ThrowsAsync<SocketException>(async () => await result.Channel!.SendAsync(new byte[1], result.Channel!.ServerEndPoint, CancellationToken.None));

        Assert.HasCount(opens, opener.Opens);
    }

    [TestMethod]
    public async Task OpenAsync_RefusedIPv4AddressWithALocalPort_BindsTheNextOnTheIPv6AnyAddress()
    {
        BindingOpener opener = new() { Refuses = true };
        UdpDatagramConnector connector = new(new FakeDnsResolver(IPAddress.Loopback, IPAddress.IPv6Loopback), TimeProvider.System, endPoint => new FakeDatagramChannel(endPoint))
        {
            LocalBinding = new LocalBinding(null, null, null, 25900, 1),
            BoundChannelOpener = opener,
            MovesToNextAddressAfterRefusal = true,
        };
        DatagramOpenResult result = await connector.OpenAsync("collector", 514, CancellationToken.None);

        await Assert.ThrowsAsync<SocketException>(async () => await result.Channel!.SendAsync(new byte[1], result.Channel!.ServerEndPoint, CancellationToken.None));

        CollectionAssert.AreEqual(new[] { "bind 0.0.0.0:25900+1 to 127.0.0.1:514", "bind [::]:25900+1 to [::1]:514" }, opener.Opens);
    }

    [TestMethod]
    public async Task OpenAsync_DeviceNameAlone_BindsTheDevice()
    {
        BindingOpener opener = new();

        DatagramOpenResult result = await Connector(opener, new LocalBinding(null, null, "eth0", 25900, 1), [IPAddress.Parse("10.0.0.5")]).OpenAsync("collector", 514, CancellationToken.None);

        Assert.IsNotNull(result.Channel, result.ErrorMessage);
        Assert.StartsWith("device eth0 ", opener.Opens.Single());
    }

    [TestMethod]
    public async Task OpenAsync_MappedDestinationThatCannotBeBound_NamesWhereItWentVia()
    {
        UdpDatagramConnector connector = new(
            new FakeDnsResolver(IPAddress.Loopback),
            TimeProvider.System,
            endPoint => new FakeDatagramChannel(endPoint),
            connectToMappings: new ConnectToMappings(["collector:514:other:515"]))
        {
            LocalBinding = new LocalBinding("nosuchif", null, null, 0, 1),
            NetworkInterfaceLookup = new Interfaces(null),
            BoundChannelOpener = new BindingOpener(),
        };

        DatagramOpenResult result = await connector.OpenAsync("collector", 514, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.InterfaceFailed, result.ExitCode);
        Assert.StartsWith("Failed to connect to collector:514 via other:515 after ", result.ErrorMessage!);
    }

    [TestMethod]
    public async Task OpenAsync_WithAUnixSocketNothingListensOn_FailsWithExit7AndOpensNothing()
    {
        BindingOpener opener = new();
        UdpDatagramConnector connector = new(new FakeDnsResolver(IPAddress.Loopback), TimeProvider.System, _ => throw new InvalidOperationException("opened"))
        {
            UnixSocket = new UnixSocketAddress("/tmp/log.sock", false),
            UnixSocketDialer = new FakeUnixDialer(new SocketException((int)SocketError.ConnectionRefused)),
        };

        DatagramOpenResult result = await connector.OpenAsync("collector", 514, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("Failed to connect to collector:514 over unix:///tmp/log.sock after 0 ms: Could not connect to server", result.ErrorMessage);
    }

    [TestMethod]
    [DataRow(true, CurlExitCode.CouldntConnect, "bind() failed; Invalid arguments")]
    [DataRow(false, CurlExitCode.SendError, "Socket is connected")]
    public async Task OpenAsync_WithAUnixSocketThatAccepts_FailsAsCurlsTftpDoes(bool runsOnWindows, CurlExitCode exitCode, string text)
    {
        FakeUnixDialer dialer = new(refuses: null);
        UdpDatagramConnector connector = new(new FakeDnsResolver(IPAddress.Loopback), TimeProvider.System, _ => throw new InvalidOperationException("opened"))
        {
            UnixSocket = new UnixSocketAddress("/tmp/log.sock", false),
            UnixSocketDialer = dialer,
            RunsOnWindows = runsOnWindows,
        };

        DatagramOpenResult result = await connector.OpenAsync("collector", 514, CancellationToken.None);

        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual(text, result.ErrorMessage);
        Assert.IsTrue(dialer.Disposed);
    }

    [TestMethod]
    public async Task OpenAsync_WithAUnixSocketPathTooLong_FailsWithExit7()
    {
        UdpDatagramConnector connector = new(new FakeDnsResolver(IPAddress.Loopback), TimeProvider.System, _ => throw new InvalidOperationException("opened"))
        {
            UnixSocket = new UnixSocketAddress("/tmp/log.sock", false),
            UnixSocketDialer = new FakeUnixDialer(new ArgumentOutOfRangeException("path")),
        };

        DatagramOpenResult result = await connector.OpenAsync("collector", 514, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
    }

    [TestMethod]
    public void WithoutLocalEnd_BoundConnector_HasNoLocalEndAndLeavesTheOriginalBound()
    {
        UdpDatagramConnector connector = new(new FakeDnsResolver(IPAddress.Loopback), TimeProvider.System)
        {
            LocalBinding = new LocalBinding("lo", null, null, 0, 1),
            UnixSocket = new UnixSocketAddress("/tmp/log.sock", false),
        };

        UdpDatagramConnector unbound = connector.WithoutLocalEnd();

        Assert.IsNull(unbound.LocalBinding);
        Assert.IsNull(unbound.UnixSocket);
        Assert.IsNotNull(connector.LocalBinding);
        Assert.IsNotNull(connector.UnixSocket);
    }

    private sealed class FakeUnixDialer(Exception? refuses) : ITcpDialer, IConnection
    {
        public bool Disposed { get; private set; }

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
            refuses is null ? ValueTask.FromResult<IConnection>(this) : ValueTask.FromException<IConnection>(refuses);

        public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask FlushAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class Interfaces(IReadOnlyList<IPAddress>? addresses) : INetworkInterfaceLookup
    {
        public IReadOnlyList<IPAddress>? FindAddresses(string interfaceName) => addresses;
    }

    private sealed class BindingOpener : IUdpChannelOpener
    {
        public List<string> Opens { get; } = [];

        public bool Refuses { get; init; }

        public IDatagramChannel Open(IPEndPoint serverEndPoint) => throw new NotSupportedException();

        public IDatagramChannel OpenFrom(IPEndPoint serverEndPoint, IPEndPoint localEndPoint, int localPortCount, ITransferEvents events)
        {
            Opens.Add($"bind {localEndPoint}+{localPortCount} to {serverEndPoint}");
            return Refuses ? new RefusedChannel(serverEndPoint) : new FakeDatagramChannel(serverEndPoint);
        }

        public async ValueTask<IDatagramChannel> OpenFromDeviceAsync(
            IPEndPoint serverEndPoint,
            string deviceName,
            bool bindsAddressAfterDevice,
            Func<CancellationToken, ValueTask<IPEndPoint>> chooseLocalEndAsync,
            int localPortCount,
            ITransferEvents events,
            CancellationToken cancellationToken)
        {
            Opens.Add($"device {deviceName} {await chooseLocalEndAsync(cancellationToken)}+{localPortCount} to {serverEndPoint}");
            return new FakeDatagramChannel(serverEndPoint);
        }
    }

    private sealed class RefusedChannel(IPEndPoint serverEndPoint) : IDatagramChannel
    {
        public EndPoint ServerEndPoint { get; } = serverEndPoint;

        public ValueTask SendAsync(ReadOnlyMemory<byte> datagram, EndPoint destination, CancellationToken cancellationToken) =>
            throw new SocketException((int)SocketError.ConnectionRefused);

        public ValueTask<DatagramReceived> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
