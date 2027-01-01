using System.ComponentModel;
using System.Net;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking.UnitTests;

/// <summary>
/// A TLS alert read after the handshake inside an HTTPS proxy's tunnel names its status, exit 56, as curl 8.24.0's Schannel
/// build does (BL-7607, ADR-1558); BL-5388 had made every one of them an aborted receive.
/// </summary>
[TestClass]
public sealed class HttpsProxyTlsAlertAfterHandshakeTests
{
    private const string DecryptFailure = "schannel: failed to read data from server: SEC_E_DECRYPT_FAILURE (0x80090330) - The specified data could not be decrypted.";

    [TestMethod]
    [DataRow(SslProtocolOfTheTunnel.Tls12, DecryptFailure)]
    public Task ReadAsync_RefusalAlertInsideATunnel_IsTheStatusHoweverTheTunnelEnds(SslProtocolOfTheTunnel protocol, string expected) =>
        AssertTunnelAlertStatusAsync(protocol, expected);

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)] // The SslStream test server cannot speak TLS 1.3 on macOS (BL-1176).
    public Task ReadAsync_RefusalAlertInsideATls13Tunnel_IsTheStatusHoweverTheTunnelEnds() =>
        AssertTunnelAlertStatusAsync(SslProtocolOfTheTunnel.Tls13, FitnessStd253Tests.UntrustedRootReadText);

    private static async Task AssertTunnelAlertStatusAsync(SslProtocolOfTheTunnel protocol, string expected)
    {
        await using var scenario = await FitnessStd253Tests.AlertScenario.ConnectAsync(new ResetTunnel(), peerVerified: true, overTls12: protocol == SslProtocolOfTheTunnel.Tls12);

        var failure = await Assert.ThrowsAsync<MissingCloseNotifyException>(() => scenario.ReadAsync());

        Assert.AreEqual(expected, failure.Message);
        CollectionAssert.AreEqual(new[] { expected }, scenario.Events.Info);
    }

    [TestMethod]
    public void AlertReadFailure_NoCertificateRequested_NamesTheAlertsStatus()
    {
        var failure = new IOException("read failed", new Win32Exception(unchecked((int)0x80090326)));

        var message = TlsFailureMessages.AlertReadFailure(failure, matchesSchannelBuild: true, presentedClientCertificate: false);

        Assert.IsNotNull(message);
        Assert.StartsWith("schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE (0x80090326)", message);
    }

    /// <summary>The TLS version inside the tunnel.</summary>
    public enum SslProtocolOfTheTunnel
    {
        /// <summary>TLS 1.2.</summary>
        Tls12,

        /// <summary>The newest the computer has.</summary>
        Tls13,
    }

    // The tunnel's own TLS connection, which has met a reset.
    private sealed class ResetTunnel : IConnection
    {
        public bool IsSecure => true;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
            ValueTask.FromException<int>(new IOException("read", new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.ConnectionReset)));

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
