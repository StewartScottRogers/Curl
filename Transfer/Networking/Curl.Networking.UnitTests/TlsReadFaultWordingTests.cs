using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// The OpenSSL build's words for a handshake message that is wrong inside (BL-7346, ADR-1967) and a record that does not decrypt
/// (BL-7360, ADR-1982), as curl 8.24.0 on OpenSSL 3.5.10 printed them during the handshake (exit 35) and once connected (exit 56).
/// </summary>
[TestClass]
public sealed class TlsReadFaultWordingTests
{
    [TestMethod]
    [DataRow(TlsAlertDescription.BadRecordMac, null, "error:0A000119:SSL routines::decryption failed or bad record mac")]
    [DataRow(TlsAlertDescription.BadRecordMac, TlsReadFault.CipherOperationFailed, "error:1C800066:Provider routines::cipher operation failed")]
    [DataRow(TlsAlertDescription.DecodeError, TlsReadFault.BadLength, "error:0A00010F:SSL routines::bad length")]
    [DataRow(TlsAlertDescription.DecodeError, TlsReadFault.LengthMismatch, "error:0A00009F:SSL routines::length mismatch")]
    [DataRow(TlsAlertDescription.DecodeError, TlsReadFault.BadExtension, "error:0A00006E:SSL routines::bad extension")]
    [DataRow(TlsAlertDescription.DecodeError, TlsReadFault.BadPacket, "error:0A0000F0:SSL routines::bad packet")]
    [DataRow(TlsAlertDescription.DecodeError, TlsReadFault.LengthTooShort, "error:0A0000A0:SSL routines::length too short")]
    [DataRow(TlsAlertDescription.HandshakeFailure, TlsReadFault.UnsafeLegacyRenegotiation, "error:0A000152:SSL routines::unsafe legacy renegotiation disabled")]
    [DataRow(TlsAlertDescription.DecodeError, TlsReadFault.BadDigestLength, "error:0A00006F:SSL routines::bad digest length")]
    [DataRow(TlsAlertDescription.DecryptError, TlsReadFault.DigestCheckFailed, "error:0A000095:SSL routines::digest check failed")]
    [DataRow(TlsAlertDescription.MissingExtension, TlsReadFault.MissingSignatureAlgorithms, "error:0A000070:SSL routines::missing sigalgs extension")]
    [DataRow(TlsAlertDescription.InternalError, TlsReadFault.SignatureAlgorithmsError, "error:0A000168:SSL routines::signature algorithms error")]
    [DataRow(TlsAlertDescription.DecodeError, TlsReadFault.UnsupportedStatusType, "error:0A000149:SSL routines::unsupported status type")]
    [DataRow(TlsAlertDescription.IllegalParameter, TlsReadFault.WrongCurve, "error:0A00017A:SSL routines::wrong curve")]
    [DataRow(TlsAlertDescription.IllegalParameter, TlsReadFault.WrongSignatureType, "error:0A000172:SSL routines::wrong signature type")]
    public void OpenSslHandBuiltHandshakeFailure_ARecordOrMessageRefused_NamesTheFault(TlsAlertDescription alert, TlsReadFault? fault, string errorString)
    {
        var failure = new TlsHandshakeFailure(alert, null) { ReadFault = fault };

        Assert.AreEqual($"TLS connect error: {errorString}", TlsFailureMessages.OpenSslHandBuiltHandshakeFailure(failure));
        Assert.AreEqual(CurlExitCode.SslConnectError, TlsFailureMessages.OpenSslHandBuiltHandshakeExitCode(failure));
    }

    [TestMethod]
    [DataRow(TlsAlertDescription.BadRecordMac, null, "error:0A000119:SSL routines::decryption failed or bad record mac")]
    [DataRow(TlsAlertDescription.BadRecordMac, TlsReadFault.CipherOperationFailed, "error:1C800066:Provider routines::cipher operation failed")]
    [DataRow(TlsAlertDescription.DecodeError, TlsReadFault.LengthTooShort, "error:0A0000A0:SSL routines::length too short")]
    [DataRow(TlsAlertDescription.DecodeError, TlsReadFault.LengthMismatch, "error:0A00009F:SSL routines::length mismatch")]
    [DataRow(TlsAlertDescription.MissingExtension, TlsReadFault.MissingSignatureAlgorithms, "error:0A000070:SSL routines::missing sigalgs extension")]
    public async Task ReadAsync_ARecordOrMessageRefusedOnceConnected_FailsWithSslReadText(TlsAlertDescription alert, TlsReadFault? fault, string errorString)
    {
        var connection = new HandBuiltTlsConnection(new RefusingStream(alert, fault), new StallingConnection(), null, string.Empty, matchesOpenSslBuild: true);

        var failure = await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));

        Assert.AreEqual($"OpenSSL SSL_read: OpenSSL/3.5.5: {errorString}, errno 0", failure.Message);
    }

    private sealed class RefusingStream(TlsAlertDescription alert, TlsReadFault? fault) : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new TlsAlertException(alert, isFromServer: false) { ReadFault = fault };
    }
}
