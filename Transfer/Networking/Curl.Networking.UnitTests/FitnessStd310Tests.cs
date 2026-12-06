using System.Net;
using System.Net.Sockets;
using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// STD-310 (BL-6444): an HTTPS proxy under TLS 1.3 that wants a client certificate and gets none
/// sends a <c>certificate_required</c> alert and resets the connection, which can refuse the CONNECT's
/// write. curl 8.23.0's OpenSSL build then fails with the alert still waiting on the socket, exit 56
/// (measured in <c>i81b4u/byo-curl:8.23.0-2026120101</c>, BL-6444 Notes); Curl let the write's
/// exception escape as exit 2.
/// </summary>
[TestClass]
public sealed class FitnessStd310Tests
{
    private const string CertificateRequiredAlert =
        "OpenSSL SSL_read: OpenSSL/3.5.5: error:0A00045C:SSL routines::tlsv13 alert certificate required, errno 0";

    private static readonly byte[] ConnectRequest = Encoding.Latin1.GetBytes("CONNECT origin:443 HTTP/1.1\r\n\r\n");

    private static IOException ResetWrite(SocketError error = SocketError.ConnectionReset) =>
        new("Unable to write data to the transport connection.", new SocketException((int)error));

    // The OpenSSL build's alert text, as SslStreamConnection words a read the alert ended.
    private static string OpenSslCertificateRequiredText() =>
        TlsFailureMessages.AlertReadFailure(
            new IOException("read failed", new InvalidOperationException("SSL_ERROR_SSL")),
            matchesSchannelBuild: false,
            presentedClientCertificate: false)!;

    [TestMethod]
    public void OpenSslAlertText_ForNoClientCertificate_IsCurlsCertificateRequiredLine() =>
        Assert.AreEqual(CertificateRequiredAlert, OpenSslCertificateRequiredText());

    [TestMethod]
    [DataRow(SocketError.ConnectionReset)]
    [DataRow(SocketError.Shutdown)]
    public async Task SendAsync_WhenTheWriteFailsAndAnAlertIsWaiting_FailsWithTheAlertAndExit56(SocketError writeError)
    {
        var connection = new ScriptedConnection([])
        {
            ExceptionOnWrite = ResetWrite(writeError),
            ReadException = new MissingCloseNotifyException(OpenSslCertificateRequiredText()),
        };

        var failure = await HttpProxyTunnelRequestSender.SendAsync(connection, ConnectRequest, CancellationToken.None);

        Assert.IsNotNull(failure);
        Assert.AreEqual(CurlExitCode.RecvError, failure.Value.FailureExitCode);
        Assert.AreEqual(CertificateRequiredAlert, failure.Value.FailureMessage);
    }

    [TestMethod]
    public async Task SendAsync_WhenTheWriteFailsAndTheReadIsReset_FailsWithTheSendFailureAndExit55()
    {
        var writeFailure = ResetWrite();
        var connection = new ScriptedConnection([])
        {
            ExceptionOnWrite = writeFailure,
            ReadException = new IOException("x", new SocketException((int)SocketError.ConnectionReset)),
        };

        var failure = await HttpProxyTunnelRequestSender.SendAsync(connection, ConnectRequest, CancellationToken.None);

        Assert.IsNotNull(failure);
        Assert.AreEqual(CurlExitCode.SendError, failure.Value.FailureExitCode);
        Assert.AreEqual(CurlSocketErrorText.SendFailure(writeFailure), failure.Value.FailureMessage);
        StringAssert.StartsWith(failure.Value.FailureMessage, "Send failure: ");
    }

    [TestMethod]
    public async Task SendAsync_WhenTheWriteFailsAndTheReadEnds_FailsWithTheSendFailureAndExit55()
    {
        var writeFailure = ResetWrite();
        var connection = new ScriptedConnection([]) { ExceptionOnWrite = writeFailure };

        var failure = await HttpProxyTunnelRequestSender.SendAsync(connection, ConnectRequest, CancellationToken.None);

        Assert.IsNotNull(failure);
        Assert.AreEqual(CurlExitCode.SendError, failure.Value.FailureExitCode);
        Assert.AreEqual(CurlSocketErrorText.SendFailure(writeFailure), failure.Value.FailureMessage);
    }

    [TestMethod]
    public async Task SendAsync_WhenTheWriteSucceeds_SendsAndFlushesTheRequestAndReturnsNull()
    {
        var connection = new ScriptedConnection([]);

        var failure = await HttpProxyTunnelRequestSender.SendAsync(connection, ConnectRequest, CancellationToken.None);

        Assert.IsNull(failure);
        CollectionAssert.AreEqual(ConnectRequest, connection.Written.ToArray());
        Assert.AreEqual(1, connection.FlushCount);
    }

    [TestMethod]
    public async Task SendAsync_WhenTheWriteFailsWithoutASocketError_LetsTheExceptionEscape()
    {
        var connection = new ScriptedConnection([]) { ExceptionOnWrite = new IOException("not a socket error") };

        await Assert.ThrowsExactlyAsync<IOException>(
            async () => await HttpProxyTunnelRequestSender.SendAsync(connection, ConnectRequest, CancellationToken.None));
    }

    [TestMethod]
    public async Task ConnectAsync_ThroughAnHttpsProxyThatAlertsAndResetsBeforeTheConnect_FailsWithTheAlertAndExit56()
    {
        // curl -sS --proxy-cacert root.pem --cacert root.pem -x https://proxy:21101 https://origin:21001/
        // against a TLS 1.3 proxy that requires a client certificate and resets after its alert.
        var proxyTls = new ScriptedConnection([])
        {
            ExceptionOnWrite = ResetWrite(),
            ReadException = new MissingCloseNotifyException(OpenSslCertificateRequiredText()),
        };
        var connector = new TcpConnector(
            new FakeDnsResolver(IPAddress.Parse("192.0.2.10")),
            new FakeTcpDialer { DialOutcome = _ => new ScriptedConnection([]) },
            new SequencedTlsProvider(),
            new ManualTimeProvider(),
            proxyTlsProvider: new SequencedTlsProvider(ConnectResult.Connected(proxyTls)));

        var result = await connector.ConnectAsync(
            new ConnectTarget("origin", 21001, UseTls: true) { Proxy = new ProxyEndpoint(ProxyKind.Https, "proxy", 21101, null) },
            CancellationToken.None);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(CertificateRequiredAlert, result.ErrorMessage);
        Assert.IsTrue(proxyTls.IsDisposed);
    }
}
