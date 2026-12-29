using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>Pins which schemes count a CONNECT reply's header lines in <c>%{num_headers}</c>, as curl 8.24.0 does (BL-7510).</summary>
[TestClass]
public sealed class ProxyTunnelHeaderCountTests
{
    [TestMethod]
    [DataRow("ftp", 0)]
    [DataRow("ftps", 0)]
    [DataRow("gopher", 0)]
    [DataRow("gophers", 0)]
    [DataRow("imap", 0)]
    [DataRow("imaps", 0)]
    [DataRow("pop3", 0)]
    [DataRow("pop3s", 0)]
    [DataRow("smtp", 0)]
    [DataRow("smtps", 0)]
    [DataRow("dict", 1)]
    [DataRow("ldap", 1)]
    [DataRow("mqtt", 1)]
    [DataRow("telnet", 1)]
    [DataRow("ws", 1)]
    [DataRow("rtsp", 1)]
    public async Task ExecuteAsync_ThroughATunnel_CountsTheReplyHeadersAsCurlDoes(string scheme, int expected)
    {
        ConnectionEndPointRecorder recorder = new();
        EndPointReportingProtocolHandler handler = new(new TunnellingHandler(recorder), recorder);
        TransferContext context = new() { Url = CurlUrl.Parse($"{scheme}://h/x"), Output = Stream.Null };

        TransferResult result = await handler.ExecuteAsync(context);

        Assert.AreEqual(expected, result.Report!.HeaderCount);
    }

    /// <summary>Connects once through a tunnel whose CONNECT reply held one header line, and succeeds.</summary>
    private sealed class TunnellingHandler(ConnectionEndPointRecorder recorder) : IProtocolHandler, IConnector
    {
        public IReadOnlyCollection<string> SupportedSchemes => [];

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            ValueTask.FromResult(ConnectResult.Connected(new EmptyConnection(), null, proxyConnectResponseCode: 200, connectReplyHeadersStored: 1, proxyConnectHeaderBytes: 27));

        public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            await new EndPointRecordingConnector(this, recorder).ConnectAsync(new ConnectTarget("h", 1, false), CancellationToken.None);
            return TransferResult.Success(0);
        }
    }

    private sealed class EmptyConnection : IConnection
    {
        public bool IsSecure => false;

        public System.Net.EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => ValueTask.FromResult(0);

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
