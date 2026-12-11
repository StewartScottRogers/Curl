using Curl.Networking.Fakes;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// A read the server's alert ends, on the OpenSSL build's connection (no <see cref="HandBuiltTlsConnection.AlertReadFailureMessage" />):
/// the alert is traced with the negotiated version and escapes as it is (BL-5330, STD-401).
/// </summary>
[TestClass]
public sealed class HandBuiltTlsConnectionServerAlertTests
{
    [TestMethod]
    public async Task ReadAsync_ServerAlertOnTheOpenSslBuild_TracesTheAlertAndLetsItEscape()
    {
        var events = new RecordingTransferEvents();
        var connection = new HandBuiltTlsConnection(new ServerAlertStream(), new StallingConnection(), null, string.Empty, matchesOpenSslBuild: true)
        {
            TraceEvents = events,
            TraceWireVersion = 0x0304,
        };

        var alert = await Assert.ThrowsExactlyAsync<TlsAlertException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));

        Assert.AreEqual(TlsAlertDescription.CertificateRequired, alert.Alert);
        var traced = Assert.ContainsSingle(events.TlsMessages);
        Assert.AreEqual(0x0304, traced.ProtocolVersion);
        Assert.AreEqual(Curl.Protocol.Abstractions.TlsContentType.Alert, traced.ContentType);
        Assert.IsFalse(traced.Sent);
        CollectionAssert.AreEqual(new byte[] { 2, (byte)TlsAlertDescription.CertificateRequired }, traced.Bytes.ToArray());
    }

    private sealed class ServerAlertStream : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => 0;

        public override long Position { get => 0; set => throw new NotSupportedException(); }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new TlsAlertException(TlsAlertDescription.CertificateRequired, isFromServer: true);

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
