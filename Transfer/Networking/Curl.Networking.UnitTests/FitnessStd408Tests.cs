using System.Net;
using System.Net.Sockets;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// STD-408: a TLS 1.3 server that requires a client certificate and closes gracefully after its alert leaves the
/// alert to be read, so verifying the server curl 8.23.0 (Schannel) prints <c>SEC_E_ILLEGAL_MESSAGE</c>'s read text on the
/// hand-built route too, where only a reset that follows the alert (STD-253) makes it <c>Recv failure: Connection was aborted</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd408Tests
{
    private const string ReadAlertText =
        "schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.";

    private const string AbortedText = "Recv failure: Connection was aborted";

    private static async Task<string> ReadFailureAsync(IConnection transportEnd, bool withTransport, TlsAlertDescription alert = TlsAlertDescription.CertificateRequired, string readAlertText = ReadAlertText)
    {
        await using var transport = new ConnectionStream(transportEnd);
        var connection = new HandBuiltTlsConnection(new ServerAlertStream(alert), new StallingConnection(), null, string.Empty, matchesOpenSslBuild: false)
        {
            AlertReadFailureMessage = readAlertText,
            ResetAfterAlertTransport = withTransport ? transport : null,
        };

        var failure = await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));
        return failure.Message;
    }

    [TestMethod]
    public async Task ReadAsync_ServerAlertThenResetVerifyingTheServer_IsTheAbortedReceive() =>
        Assert.AreEqual(AbortedText, await ReadFailureAsync(new ResettingConnection(), withTransport: true));

    [TestMethod]
    public async Task ReadAsync_ServerAlertThenGracefulCloseVerifyingTheServer_IsTheStatusReadText()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        await server.DisposeAsync();

        Assert.AreEqual(ReadAlertText, await ReadFailureAsync(new StreamConnection(client, null), withTransport: true));
    }

    [TestMethod]
    public async Task ReadAsync_ServerAlertWithNoTransportToAsk_IsTheStatusReadText() =>
        Assert.AreEqual(ReadAlertText, await ReadFailureAsync(new ResettingConnection(), withTransport: false));

    [TestMethod]
    [DataRow(ReadAlertText, "schannel: failed to read data from server: SEC_E_CERT_UNKNOWN (0x80090327) - An unknown error occurred while processing the certificate.", DisplayName = "read text names the status")]
    [DataRow(AbortedText, AbortedText, DisplayName = "aborted receive stays")]
    public async Task ReadAsync_CertificateUnknownAlert_IsSchannelsCertUnknownStatus(string readAlertText, string expected) =>
        Assert.AreEqual(expected, await ReadFailureAsync(new ResettingConnection(), withTransport: false, TlsAlertDescription.CertificateUnknown, readAlertText));

    private sealed class ServerAlertStream(TlsAlertDescription alert) : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => 0;

        public override long Position { get => 0; set => throw new NotSupportedException(); }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new TlsAlertException(alert, isFromServer: true);

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }

    private sealed class ResettingConnection : IConnection
    {
        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
            ValueTask.FromException<int>(new IOException("read", new SocketException((int)SocketError.ConnectionReset)));

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
