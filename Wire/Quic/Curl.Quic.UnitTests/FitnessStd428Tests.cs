using Curl.Protocol.Abstractions;
using Curl.Testing;
using Curl.Tls;

namespace Curl.Quic;

/// <summary>
/// STD-428: curl 8.23.0 ends a QUIC connect the server closed during the handshake with
/// "Failed to connect to host:port after N ms: Could not connect to server" (exit 7), whatever
/// TLS alert the server closed with; the server's own wording only reaches the verbose lines.
/// </summary>
[TestClass]
public sealed class FitnessStd428Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(TlsAlertDescription.HandshakeFailure, DisplayName = "HandshakeFailure (no supported key share)")]
    [DataRow(TlsAlertDescription.InternalError, DisplayName = "InternalError (Caddy reached by IP)")]
    public void FromServerClose_ATlsAlertDuringTheHandshake_EndsWithFailedToConnectAtExit7(TlsAlertDescription alert)
    {
        Diagnostics.Arrange("alert", alert);
        QuicConnectionCloseFrame close = new((ulong)QuicHandshakeFailures.CryptoError(alert), 0x06, ReadOnlyMemory<byte>.Empty);

        QuicHandshakeFailure failure = QuicHandshakeFailures.FromServerClose(close, handshakeComplete: false);

        Diagnostics.Assert("exit code", CurlExitCode.CouldntConnect, failure.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntConnect, failure.ExitCode);
        Assert.IsTrue(failure.EndsWithFailedToConnect);
        Assert.IsNull(failure.ClosingWords);
        Assert.AreEqual($"The server closed the QUIC connection with TLS alert {alert}.", failure.Message);
    }

    [TestMethod]
    public void FromServerClose_AfterTheHandshake_DoesNotEndWithFailedToConnect()
    {
        QuicConnectionCloseFrame close = new(0x128, 0, ReadOnlyMemory<byte>.Empty);

        QuicHandshakeFailure failure = QuicHandshakeFailures.FromServerClose(close, handshakeComplete: true);

        Assert.IsFalse(failure.EndsWithFailedToConnect);
    }
}
