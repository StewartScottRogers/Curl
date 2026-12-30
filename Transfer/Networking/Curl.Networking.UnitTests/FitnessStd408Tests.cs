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

        await connection.WriteAsync(new byte[1], CancellationToken.None);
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

    // curl's failf writes the text under -v too (STD-441); the reader writes an aborted receive's line (BL-7586).
    [TestMethod]
    [DataRow(false, 1)]
    [DataRow(true, 0)]
    public async Task ReadAsync_ServerAlert_WritesTheStatusTextUnderVerboseOnce(bool resetFollows, int lines)
    {
        await using var transport = new ConnectionStream(new ResettingConnection());
        var events = new RecordingTransferEvents();
        var connection = new HandBuiltTlsConnection(new ServerAlertStream(TlsAlertDescription.UnknownCa), new StallingConnection(), null, string.Empty, matchesOpenSslBuild: false)
        {
            AlertReadFailureMessage = ReadAlertText,
            ResetAfterAlertTransport = resetFollows ? transport : null,
            TicketEvents = events,
        };

        var failure = await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));

        CollectionAssert.AreEqual(resetFollows ? new[] { "schannel: recv returned error 56" } : [], failure.VerboseLines.ToArray());
        Assert.HasCount(lines, events.Info);
    }

    // The read-ahead of -k met the reset before any plaintext: the failed receive, exit 56, stands for a failed send (BL-7416).
    [TestMethod]
    [DataRow(true, false, true)]
    [DataRow(false, false, false)]
    [DataRow(true, true, false)]
    public async Task ReadAsync_ResetMetByTheReadAhead_IsTheFailedReceiveUntilPlaintextCame(bool readsAhead, bool afterPlaintext, bool isReceiveText)
    {
        await using var transport = new ConnectionStream(new ResettingConnection());
        if (readsAhead)
        {
            transport.StartReadAhead();
        }

        var connection = new HandBuiltTlsConnection(new ResetAfterStream(afterPlaintext ? 1 : 0), new StallingConnection(), null, string.Empty, matchesOpenSslBuild: false)
        {
            ReadAheadTransport = transport,
        };
        if (afterPlaintext)
        {
            await connection.ReadAsync(new byte[8], CancellationToken.None);
        }

        var failure = await Assert.ThrowsAsync<IOException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));

        Assert.AreEqual(isReceiveText, failure is MissingCloseNotifyException);
    }

    // Gives one byte at each of the first reads, then fails as a reset socket does.
    private sealed class ResetAfterStream(int reads) : MemoryStream
    {
        private int _readsLeft = reads;

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            _readsLeft-- > 0
                ? ValueTask.FromResult(1)
                : throw new IOException("reset", new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.ConnectionReset));
    }

    // Measured with curl 8.24.0's Schannel build against a TLS 1.3 server that sent each alert after the handshake (BL-7586).
    [TestMethod]
    [DataRow(20, "SEC_E_MESSAGE_ALTERED (0x8009030f) - The message or signature supplied for verification has been altered")]
    [DataRow(42, "SEC_E_CERT_UNKNOWN (0x80090327) - An unknown error occurred while processing the certificate.")]
    [DataRow(44, "CRYPT_E_REVOKED (0x80092010) - The certificate is revoked.")]
    [DataRow(45, "SEC_E_CERT_EXPIRED (0x80090328) - The received certificate has expired.")]
    [DataRow(48, "SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.")]
    [DataRow(49, "SEC_E_LOGON_DENIED (0x8009030c) - The logon attempt failed")]
    [DataRow(51, "SEC_E_DECRYPT_FAILURE (0x80090330) - The specified data could not be decrypted.")]
    [DataRow(80, "SEC_E_INTERNAL_ERROR (0x80090304) - The Local Security Authority cannot be contacted")]
    public async Task ReadAsync_ServerAlert_IsTheStatusSchannelHasForIt(int alert, string status) =>
        Assert.AreEqual("schannel: failed to read data from server: " + status, await ReadFailureAsync(new ResettingConnection(), withTransport: false, (TlsAlertDescription)alert));

    private sealed class ServerAlertStream(TlsAlertDescription alert) : Stream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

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
