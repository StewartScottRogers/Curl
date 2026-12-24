using System.Net;
using System.Net.Sockets;
using Curl.Engine;
using Curl.Networking;
using Curl.Protocol.Abstractions;
using Curl.Quic;
using Curl.Tls;

namespace Curl.Console;

/// <summary>
/// Pins that the dialing runner sends its <c>--http3</c> and <c>--http3-only</c> QUIC datagrams through
/// the run's injected <see cref="IDatagramConnector" />, not a real UDP socket, so an in-process HTTP/3
/// server answers them (BL-2260).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerHttp3DatagramConnectorTests
{
    [TestMethod]
    public async Task RunAsync_WithHttp3Only_OpensTheQuicChannelThroughTheDatagramConnectorAndSendsTheInitialThroughIt()
    {
        RecordingDatagramConnector datagrams = new();

        int exitCode = await CurlComposition.CreateRunner(
                new MemoryStream(),
                new MemoryStream(),
                new MemoryStream(),
                new RefusingTcpDialer(),
                new LoopbackDnsResolver(),
                datagrams,
                parsesAsWindowsBuild: false, parsesAsQuicBuild: true)
            .RunAsync(["-s", "--http3-only", "https://127.0.0.1:47260/"]);

        Assert.AreEqual((int)CurlExitCode.RecvError, exitCode);
        CollectionAssert.AreEqual(new[] { "127.0.0.1:47260" }, datagrams.Opened);
        Assert.IsNotEmpty(datagrams.Sent);
        Assert.IsGreaterThanOrEqualTo(1200, datagrams.Sent[0].Length);
        Assert.AreEqual(new IPEndPoint(IPAddress.Loopback, 47260), datagrams.SentTo[0]);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task RunAsync_WithHttp3Only_AsksForTheCertificateStatusOnEveryPlatformWhenCertStatusIsGiven(bool certStatus)
    {
        RecordingDatagramConnector datagrams = new();
        string[] option = certStatus ? ["--cert-status"] : [];

        await CurlComposition.CreateRunner(
                new MemoryStream(),
                new MemoryStream(),
                new MemoryStream(),
                new RefusingTcpDialer(),
                new LoopbackDnsResolver(),
                datagrams,
                parsesAsWindowsBuild: false, parsesAsQuicBuild: true)
            .RunAsync(["-s", "--http3-only", .. option, "https://127.0.0.1:47260/"]);

        Assert.AreEqual(certStatus, ClientHelloIn(datagrams.Sent).Extensions.Any(extension => extension.Type == TlsExtensionType.StatusRequest));
    }

    // Measured with curl 8.24.0 on Windows: over QUIC a CURL_CA_BUNDLE that does not exist is exit 77, and over TCP Schannel never reads it (ADR-1896).
    [TestMethod]
    [DataRow("--http3-only", CurlExitCode.SslCacertBadfile)]
    [DataRow("--http1.1", CurlExitCode.CouldntConnect)]
    public async Task RunAsync_OnTheWindowsBuildWithAMissingCurlCaBundle_FailsWithExit77OverHttp3Alone(string version, CurlExitCode expected)
    {
        RecordingDatagramConnector datagrams = new();

        int exitCode = await CurlComposition.CreateRunner(
                new MemoryStream(),
                new MemoryStream(),
                new MemoryStream(),
                new RefusingTcpDialer(),
                new LoopbackDnsResolver(),
                datagrams,
                parsesAsWindowsBuild: true, parsesAsQuicBuild: true,
                readEnvironmentVariable: name => name == "CURL_CA_BUNDLE" ? Path.Combine(AppContext.BaseDirectory, "no-such-bundle.pem") : null)
            .RunAsync(["-s", version, "https://127.0.0.1:47260/"]);

        Assert.AreEqual((int)expected, exitCode);
    }

    // The ClientHello the client's first Initial packets carry, which may take more than one datagram.
    private static ClientHello ClientHelloIn(IReadOnlyList<byte[]> datagrams)
    {
        QuicCryptoReassembler received = new();
        List<byte> bytes = [];
        QuicLongHeaderPacket first = (QuicLongHeaderPacket)QuicPacketCodec.Decode(datagrams[0], 0).Packet;
        using QuicPacketProtection protection = QuicPacketProtection.CreateClientInitial(first.DestinationConnectionId.Span);
        foreach (byte[] datagram in datagrams)
        {
            QuicLongHeaderPacket packet = (QuicLongHeaderPacket)protection.Unprotect(datagram, 0, null).Packet!;
            foreach (QuicCryptoFrame frame in QuicFrameCodec.Decode(packet.Payload, QuicPacketType.Initial).OfType<QuicCryptoFrame>())
            {
                bytes.AddRange(received.Receive(frame));
            }
        }

        return ClientHello.Decode(HandshakeMessageReader.Read(bytes.ToArray()).Message!.Body).Value;
    }

    [TestMethod]
    public void CreateDatagramConnectorQuicDialer_UnderTraceConfigHttp3_WritesTheHttp3ConnectionLines()
    {
        Curl.Cli.CommandLineOptions options = Curl.Cli.CommandLineParser.Parse(["--trace-config", "http/3", "https://h3.example/"], _ => true).Options!;

        QuicDialer dialer = EngineComposition.CreateDatagramConnectorQuicDialer(EasyOptionsFromCommandLine.TraceComponentsOf(options), new TlsClientOptions(), new RecordingDatagramConnector());

        Assert.IsTrue(dialer.WritesHttp3ConnectionLines);
    }

    /// <summary>A dialer that refuses every address, so no TCP connection is made.</summary>
    private sealed class RefusingTcpDialer : ITcpDialer
    {
        public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken) =>
            throw new SocketException((int)SocketError.ConnectionRefused);

        public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            DialAsync(endPoint, cancellationToken);

        public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("No Unix socket is dialled.");
    }

    /// <summary>
    /// A datagram connector that records each open and every datagram sent, and whose channel's
    /// receive fails as a reset socket does.
    /// </summary>
    private sealed class RecordingDatagramConnector : IDatagramConnector
    {
        public List<string> Opened { get; } = [];

        public List<byte[]> Sent { get; } = [];

        public List<EndPoint> SentTo { get; } = [];

        public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken)
        {
            lock (Opened)
            {
                Opened.Add($"{host}:{port}");
            }

            return ValueTask.FromResult(DatagramOpenResult.Opened(new Channel(this, new IPEndPoint(IPAddress.Parse(host), port))));
        }

        private sealed class Channel(RecordingDatagramConnector connector, IPEndPoint endPoint) : IDatagramChannel
        {
            public EndPoint ServerEndPoint => endPoint;

            public ValueTask SendAsync(ReadOnlyMemory<byte> datagram, EndPoint destination, CancellationToken cancellationToken)
            {
                lock (connector.Sent)
                {
                    connector.Sent.Add(datagram.ToArray());
                    connector.SentTo.Add(destination);
                }

                return ValueTask.CompletedTask;
            }

            public ValueTask<DatagramReceived> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
                ValueTask.FromException<DatagramReceived>(new SocketException((int)SocketError.ConnectionReset));

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
