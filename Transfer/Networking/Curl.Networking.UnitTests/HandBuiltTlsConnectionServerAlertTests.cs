using Curl.Networking.Fakes;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// A read the server's alert ends, on the OpenSSL build's connection (no <see cref="HandBuiltTlsConnection.AlertReadFailureMessage" />):
/// the alert is traced with the negotiated version, and the read fails with curl 8.23.0's <c>SSL_read</c> text for
/// it, which <c>-v</c> also shows (BL-5330, STD-401).
/// </summary>
[TestClass]
public sealed class HandBuiltTlsConnectionServerAlertTests
{
    private const string CertificateRequiredReadFailure =
        "OpenSSL SSL_read: OpenSSL/3.5.5: error:0A00045C:SSL routines::tlsv13 alert certificate required, errno 0";

    [TestMethod]
    public async Task ReadAsync_ServerAlertOnTheOpenSslBuild_TracesTheAlertAndFailsWithSslReadText()
    {
        var events = new RecordingTransferEvents();
        var connection = new HandBuiltTlsConnection(new ServerAlertStream(), new StallingConnection(), null, string.Empty, matchesOpenSslBuild: true)
        {
            TraceEvents = events,
            TraceWireVersion = 0x0304,
        };

        var failure = await Assert.ThrowsExactlyAsync<Curl.Protocol.Abstractions.MissingCloseNotifyException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));

        Assert.AreEqual(CertificateRequiredReadFailure, failure.Message);
        CollectionAssert.AreEqual(new[] { CertificateRequiredReadFailure }, events.Info.ToArray());
        var traced = Assert.ContainsSingle(events.TlsMessages);
        Assert.AreEqual(0x0304, traced.ProtocolVersion);
        Assert.AreEqual(Curl.Protocol.Abstractions.TlsContentType.Alert, traced.ContentType);
        Assert.IsFalse(traced.Sent);
        CollectionAssert.AreEqual(new byte[] { 2, (byte)TlsAlertDescription.CertificateRequired }, traced.Bytes.ToArray());
    }

    [TestMethod]
    public async Task ReadAsync_ServerAlertWithoutTraceEvents_FailsWithSslReadText()
    {
        var connection = new HandBuiltTlsConnection(new ServerAlertStream(), new StallingConnection(), null, string.Empty, matchesOpenSslBuild: true);

        var failure = await Assert.ThrowsExactlyAsync<Curl.Protocol.Abstractions.MissingCloseNotifyException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));

        Assert.AreEqual(CertificateRequiredReadFailure, failure.Message);
    }

    [TestMethod]
    [DataRow(TlsAlertDescription.CertificateRequired, "error:0A00045C:SSL routines::tlsv13 alert certificate required", DisplayName = "certificate_required")]
    [DataRow(TlsAlertDescription.InternalError, "error:0A000438:SSL routines::tlsv1 alert internal error", DisplayName = "internal_error")]
    [DataRow((TlsAlertDescription)200, "error:0A0004B0:SSL routines::reason(1200)", DisplayName = "unnamed alert")]
    public void OpenSslHandBuiltAlertReadFailure_Alert_WordsSslReadsErrorString(TlsAlertDescription alert, string errorString)
    {
        var message = TlsFailureMessages.OpenSslHandBuiltAlertReadFailure(alert);

        Assert.AreEqual($"OpenSSL SSL_read: OpenSSL/3.5.5: {errorString}, errno 0", message);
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
