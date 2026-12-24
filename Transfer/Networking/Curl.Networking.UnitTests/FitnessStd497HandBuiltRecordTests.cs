using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;
using TlsContentType = Curl.Protocol.Abstractions.TlsContentType;

namespace Curl.Networking;

/// <summary>
/// STD-497: what the OpenSSL build's <c>-v</c> run, which takes the hand-built client, says for a
/// record it cannot accept, as curl 8.24.0 on OpenSSL 3.5.10 does (measured, BL-7040).
/// </summary>
[TestClass]
public sealed class FitnessStd497HandBuiltRecordTests
{
    [TestMethod]
    [DataRow(TlsAlertDescription.BadRecordMac, "error:0A000119:SSL routines::decryption failed or bad record mac")]
    [DataRow(TlsAlertDescription.RecordOverflow, "error:0A000096:SSL routines::encrypted length too long")]
    public async Task ReadAsync_RecordTheClientRefuses_TracesTheSentAlertAndFailsWithSslReadText(TlsAlertDescription alert, string errorString)
    {
        var events = new RecordingTransferEvents();
        var connection = new HandBuiltTlsConnection(new RefusedRecordStream(alert), new StallingConnection(), null, string.Empty, matchesOpenSslBuild: true)
        {
            TraceEvents = events,
            TraceWireVersion = 0x0304,
        };

        var failure = await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));

        var expected = $"OpenSSL SSL_read: OpenSSL/3.5.5: {errorString}, errno 0";
        Assert.AreEqual(expected, failure.Message);
        CollectionAssert.AreEqual(new[] { expected }, events.Info.ToArray());
        var traced = Assert.ContainsSingle(events.TlsMessages);
        Assert.IsTrue(traced.Sent);
        Assert.AreEqual(TlsContentType.Alert, traced.ContentType);
        CollectionAssert.AreEqual(new byte[] { 2, (byte)alert }, traced.Bytes.ToArray());
    }

    [TestMethod]
    [DataRow(TlsAlertDescription.IllegalParameter, "error:0A000098:SSL routines::excessive message size")]
    [DataRow(TlsAlertDescription.UnexpectedMessage, "error:0A0000F4:SSL routines::unexpected message")]
    public async Task ReadAsync_HandshakeMessageTheClientRefusesByItsHeader_FailsWithSslReadText(TlsAlertDescription alert, string errorString)
    {
        var connection = new HandBuiltTlsConnection(new RefusedRecordStream(alert, isMessageRefusedByHeader: true), new StallingConnection(), null, string.Empty, matchesOpenSslBuild: true);

        var failure = await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));

        Assert.AreEqual($"OpenSSL SSL_read: OpenSSL/3.5.5: {errorString}, errno 0", failure.Message);
    }

    [TestMethod]
    public async Task ReadAsync_RefusedRecordWithoutTraceEvents_FailsWithSslReadText()
    {
        var connection = new HandBuiltTlsConnection(new RefusedRecordStream(TlsAlertDescription.BadRecordMac), new StallingConnection(), null, string.Empty, matchesOpenSslBuild: true);

        var failure = await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));

        StringAssert.Contains(failure.Message, "bad record mac", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task ReadAsync_ClientAlertWithNoMeasuredText_EscapesAsItIs()
    {
        var connection = new HandBuiltTlsConnection(new RefusedRecordStream(TlsAlertDescription.DecodeError), new StallingConnection(), null, string.Empty, matchesOpenSslBuild: true);

        await Assert.ThrowsExactlyAsync<TlsAlertException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));
    }

    [TestMethod]
    [DataRow(TlsHandshakeFailureOrigin.AlertSent, TlsAlertDescription.RecordOverflow, "error:0A000092:SSL routines::data length too long")]
    [DataRow(TlsHandshakeFailureOrigin.AlertReceived, TlsAlertDescription.CloseNotify, "error:00000000:lib(0)::reason(0)")]
    public void OpenSslHandBuiltHandshakeFailure_RefusedHandshakeRecord_IsOpenSslsOwnError(TlsHandshakeFailureOrigin origin, TlsAlertDescription alert, string errorString) =>
        Assert.AreEqual(
            $"TLS connect error: {errorString}",
            TlsFailureMessages.OpenSslHandBuiltHandshakeFailure(new TlsHandshakeFailure(alert, null) { Origin = origin }));

    private sealed class RefusedRecordStream(TlsAlertDescription alert, bool isMessageRefusedByHeader = false) : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new TlsAlertException(alert, isFromServer: false) { IsMessageRefusedByHeader = isMessageRefusedByHeader };
    }
}
