using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// The OpenSSL build's words for a handshake message that is wrong inside, as curl 8.24.0 on OpenSSL 4.1.1 printed them
/// during the handshake (exit 35) and once connected (exit 56) (BL-7346, ADR-1967).
/// </summary>
[TestClass]
public sealed class TlsMessageFaultWordingTests
{
    [TestMethod]
    [DataRow(TlsAlertDescription.DecodeError, TlsMessageFault.BadLength, "error:0A00010F:SSL routines::bad length")]
    [DataRow(TlsAlertDescription.DecodeError, TlsMessageFault.LengthMismatch, "error:0A00009F:SSL routines::length mismatch")]
    [DataRow(TlsAlertDescription.DecodeError, TlsMessageFault.BadExtension, "error:0A00006E:SSL routines::bad extension")]
    [DataRow(TlsAlertDescription.DecodeError, TlsMessageFault.BadPacket, "error:0A0000F0:SSL routines::bad packet")]
    [DataRow(TlsAlertDescription.DecodeError, TlsMessageFault.LengthTooShort, "error:0A0000A0:SSL routines::length too short")]
    [DataRow(TlsAlertDescription.HandshakeFailure, TlsMessageFault.UnsafeLegacyRenegotiation, "error:0A000152:SSL routines::unsafe legacy renegotiation disabled")]
    [DataRow(TlsAlertDescription.DecodeError, TlsMessageFault.BadDigestLength, "error:0A00006F:SSL routines::bad digest length")]
    [DataRow(TlsAlertDescription.DecryptError, TlsMessageFault.DigestCheckFailed, "error:0A000095:SSL routines::digest check failed")]
    [DataRow(TlsAlertDescription.MissingExtension, TlsMessageFault.MissingSignatureAlgorithms, "error:0A000070:SSL routines::missing sigalgs extension")]
    [DataRow(TlsAlertDescription.InternalError, TlsMessageFault.SignatureAlgorithmsError, "error:0A000168:SSL routines::signature algorithms error")]
    [DataRow(TlsAlertDescription.DecodeError, TlsMessageFault.UnsupportedStatusType, "error:0A000149:SSL routines::unsupported status type")]
    [DataRow(TlsAlertDescription.IllegalParameter, TlsMessageFault.WrongCurve, "error:0A00017A:SSL routines::wrong curve")]
    [DataRow(TlsAlertDescription.IllegalParameter, TlsMessageFault.WrongSignatureType, "error:0A000172:SSL routines::wrong signature type")]
    public void OpenSslHandBuiltHandshakeFailure_AMessageWrongInside_NamesTheFault(TlsAlertDescription alert, TlsMessageFault fault, string errorString)
    {
        var failure = new TlsHandshakeFailure(alert, null) { MessageFault = fault };

        Assert.AreEqual($"TLS connect error: {errorString}", TlsFailureMessages.OpenSslHandBuiltHandshakeFailure(failure));
        Assert.AreEqual(CurlExitCode.SslConnectError, TlsFailureMessages.OpenSslHandBuiltHandshakeExitCode(failure));
    }

    [TestMethod]
    [DataRow(TlsAlertDescription.DecodeError, TlsMessageFault.LengthMismatch, "error:0A00009F:SSL routines::length mismatch")]
    [DataRow(TlsAlertDescription.MissingExtension, TlsMessageFault.MissingSignatureAlgorithms, "error:0A000070:SSL routines::missing sigalgs extension")]
    public async Task ReadAsync_AMessageWrongInsideOnceConnected_FailsWithSslReadText(TlsAlertDescription alert, TlsMessageFault fault, string errorString)
    {
        var connection = new HandBuiltTlsConnection(new RefusedMessageStream(alert, fault), new StallingConnection(), null, string.Empty, matchesOpenSslBuild: true);

        var failure = await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));

        Assert.AreEqual($"OpenSSL SSL_read: OpenSSL/3.5.5: {errorString}, errno 0", failure.Message);
    }

    private sealed class RefusedMessageStream(TlsAlertDescription alert, TlsMessageFault fault) : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new TlsAlertException(alert, isFromServer: false) { MessageFault = fault };
    }
}
