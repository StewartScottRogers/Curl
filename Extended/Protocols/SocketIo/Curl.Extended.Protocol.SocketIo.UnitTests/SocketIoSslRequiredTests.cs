using System.Net;
using Curl.Protocol.Abstractions;
using Curl.WebSocket;

namespace Curl.Extended.Protocol.SocketIo;

/// <summary>Checks that <c>--ssl-reqd</c> never lets a cleartext scheme send anything (ADR-1704, EXT-264).</summary>
[TestClass]
public sealed class SocketIoSslRequiredTests
{
    [TestMethod]
    [DataRow("socketio://h/", "Requested SSL level failed: socketio:// cannot give the TLS --ssl-reqd requires; use socketios://")]
    public async Task ExecuteAsync_SslReqdOnACleartextScheme_FailsWithExit64BeforeConnecting(string url, string message)
    {
        CountingFailingConnector connector = new();

        TransferResult result = await RunAsync(connector, url, TransportSecurityLevel.Required);

        Assert.AreEqual(CurlExitCode.UseSslFailed, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        Assert.AreEqual(0, connector.Connects);
    }

    [TestMethod]
    public async Task ExecuteAsync_SslOnlyTriedOnACleartextScheme_GoesOnToConnect()
    {
        CountingFailingConnector connector = new();

        TransferResult result = await RunAsync(connector, "socketio://h/", TransportSecurityLevel.Try);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(1, connector.Connects);
    }

    [TestMethod]
    public async Task ExecuteAsync_SslReqdOnTheTlsScheme_GoesOnToConnect()
    {
        CountingFailingConnector connector = new();

        TransferResult result = await RunAsync(connector, "socketios://h/", TransportSecurityLevel.Required);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(1, connector.Connects);
    }

    private static async Task<TransferResult> RunAsync(IConnector connector, string url, TransportSecurityLevel sslLevel) =>
        await new SocketIoProtocolHandler(connector, new ZeroWebSocketRandom()).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("bob", "bpw"),
            SslLevel = sslLevel,
        });

    private sealed class CountingFailingConnector : IConnector
    {
        public int Connects { get; private set; }

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Connects++;
            return ValueTask.FromResult(ConnectResult.Failed(CurlExitCode.CouldntConnect, "no server"));
        }
    }
    private sealed class ZeroWebSocketRandom : IWebSocketRandomSource
    {
        public void Fill(Span<byte> destination) => destination.Clear();
    }
}
