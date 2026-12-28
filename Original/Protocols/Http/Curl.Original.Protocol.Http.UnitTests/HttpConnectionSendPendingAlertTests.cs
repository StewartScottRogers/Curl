using System.Net;
using System.Net.Sockets;

using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// BL-6474 (STD-310): a request written to a TLS 1.3 server that wants a client certificate and gets
/// none meets the server's <c>certificate_required</c> alert and reset. curl 8.23.0's OpenSSL build
/// fails the request, direct <c>https://</c> and plain <c>http://</c> through an HTTPS proxy alike,
/// with the alert, exit 56 (measured in <c>i81b4u/byo-curl:8.23.0-2026120101</c>, BL-6474 Notes);
/// Curl failed it as <c>Send failure: Broken pipe</c>, exit 55.
/// </summary>
[TestClass]
public sealed class HttpConnectionSendPendingAlertTests
{
    private const string CertificateRequiredAlert =
        "OpenSSL SSL_read: OpenSSL/4.1.1: error:0A00045C:SSL routines::tlsv13 alert certificate required, errno 0";

    private static readonly byte[] Request = "GET / HTTP/1.1\r\nHost: proxy\r\n\r\n"u8.ToArray();

    private static IOException ResetWrite() =>
        new("Unable to write data to the transport connection.", new SocketException((int)SocketError.ConnectionReset));

    [TestMethod]
    public async Task WriteAsync_WhenTheWriteIsResetAndAnAlertIsWaiting_FailsWithTheAlertAndExit56()
    {
        ResetRequestConnection connection = new(ResetWrite(), new MissingCloseNotifyException(CertificateRequiredAlert));

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(
            async () => await HttpConnectionSend.WriteAsync(connection, Request, CancellationToken.None));

        Assert.AreEqual(CurlExitCode.RecvError, failure.ExitCode);
        Assert.AreEqual(CertificateRequiredAlert, failure.Message);
        Assert.AreEqual(1, connection.Reads);
    }

    [TestMethod]
    public async Task WriteAsync_WhenTheWaitingFailureNamesAnotherExitCode_FailsWithThatCode()
    {
        ResetRequestConnection connection = new(ResetWrite(), new MissingCloseNotifyException("schannel: x") { ExitCode = CurlExitCode.SslConnectError });

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(
            async () => await HttpConnectionSend.WriteAsync(connection, Request, CancellationToken.None));

        Assert.AreEqual(CurlExitCode.SslConnectError, failure.ExitCode);
        Assert.AreEqual("schannel: x", failure.Message);
    }

    [TestMethod]
    [DataRow("HTTP/2 stream 1 reset by server (error 0x8 CANCEL)", "HTTP/2 stream 1 reset by server (error 0x8 CANCEL)")]
    [DataRow(null, "Failure when receiving data from the peer")]
    public async Task WriteAsync_WhenTheProxyEndedTheHttp2Tunnel_FailsAsTheReceiveThatMetItWithExit56(string? curlMessage, string expected)
    {
        ResetRequestConnection connection = new(new HttpProxyTunnelEndedException(curlMessage), readFailure: null);

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(
            async () => await HttpConnectionSend.WriteAsync(connection, Request, CancellationToken.None));

        Assert.AreEqual(CurlExitCode.RecvError, failure.ExitCode);
        Assert.AreEqual(expected, failure.Message);
        CollectionAssert.AreEqual(curlMessage is null ? Array.Empty<string>() : new[] { curlMessage }, failure.InfoLines.ToArray());
        Assert.AreEqual(0, connection.Reads);
    }

    [TestMethod]
    public async Task FlushAsync_WhenTheFlushIsResetAndAnAlertIsWaiting_FailsWithTheAlertAndExit56()
    {
        ResetRequestConnection connection = new(ResetWrite(), new MissingCloseNotifyException(CertificateRequiredAlert)) { FailFlush = true };

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(
            async () => await HttpConnectionSend.FlushAsync(connection, CancellationToken.None));

        Assert.AreEqual(CurlExitCode.RecvError, failure.ExitCode);
        Assert.AreEqual(CertificateRequiredAlert, failure.Message);
    }

    [TestMethod]
    public async Task WriteAsync_WhenTheWriteIsResetAndTheReadIsResetToo_FailsWithTheSendFailureAndExit55()
    {
        IOException reset = ResetWrite();
        ResetRequestConnection connection = new(reset, new IOException("x", new SocketException((int)SocketError.ConnectionReset)));

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(
            async () => await HttpConnectionSend.WriteAsync(connection, Request, CancellationToken.None));

        Assert.AreEqual(CurlExitCode.SendError, failure.ExitCode);
        Assert.AreEqual(CurlSocketErrorText.SendFailure(reset), failure.Message);
        StringAssert.StartsWith(failure.Message, "Send failure: ");
    }

    [TestMethod]
    public async Task WriteAsync_WhenTheWriteIsResetAndTheReadEnds_FailsWithTheSendFailureAndExit55()
    {
        ResetRequestConnection connection = new(ResetWrite(), readFailure: null);

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(
            async () => await HttpConnectionSend.WriteAsync(connection, Request, CancellationToken.None));

        Assert.AreEqual(CurlExitCode.SendError, failure.ExitCode);
        Assert.AreEqual(1, connection.Reads);
    }

    [TestMethod]
    public async Task WriteAsync_WhenAPlainConnectionIsReset_FailsWithExit55WithoutReading()
    {
        ResetRequestConnection connection = new(ResetWrite(), new MissingCloseNotifyException(CertificateRequiredAlert)) { Secure = false };

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(
            async () => await HttpConnectionSend.WriteAsync(connection, Request, CancellationToken.None));

        Assert.AreEqual(CurlExitCode.SendError, failure.ExitCode);
        Assert.AreEqual(0, connection.Reads);
    }

    [TestMethod]
    public async Task WriteAsync_WhenTheFailureIsNotASocketError_FailsWithExit55WithoutReading()
    {
        ResetRequestConnection connection = new(new IOException("not a socket error"), new MissingCloseNotifyException(CertificateRequiredAlert));

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(
            async () => await HttpConnectionSend.WriteAsync(connection, Request, CancellationToken.None));

        Assert.AreEqual(CurlExitCode.SendError, failure.ExitCode);
        Assert.AreEqual(HttpTransferMessages.SendFailed, failure.Message);
        Assert.AreEqual(0, connection.Reads);
    }

    [TestMethod]
    public async Task WriteAsync_WhenTheDeferredHandshakeFailed_FailsAsTheHandshakeWithoutReading()
    {
        ResetRequestConnection connection = new(
            new DeferredTlsHandshakeFailedException(CurlExitCode.SslConnectError, "TLS connect error"),
            new MissingCloseNotifyException(CertificateRequiredAlert));

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(
            async () => await HttpConnectionSend.WriteAsync(connection, Request, CancellationToken.None));

        Assert.AreEqual(CurlExitCode.SslConnectError, failure.ExitCode);
        Assert.AreEqual(0, connection.Reads);
    }

    [TestMethod]
    public async Task WriteAsync_WhenAnHttpStreamConnectionIsReset_FailsWithExit55WithoutReading()
    {
        ResetRequestStreamConnection connection = new(ResetWrite(), new MissingCloseNotifyException(CertificateRequiredAlert));

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(
            async () => await HttpConnectionSend.WriteAsync(connection, Request, CancellationToken.None));

        Assert.AreEqual(CurlExitCode.SendError, failure.ExitCode);
        Assert.AreEqual(0, connection.Reads);
    }

    [TestMethod]
    public async Task WriteAsync_WhenTheWriteSucceeds_WritesTheBytesWithoutReading()
    {
        ResetRequestConnection connection = new(ResetWrite(), readFailure: null) { FailWrite = false };

        await HttpConnectionSend.WriteAsync(connection, Request, CancellationToken.None);

        Assert.AreEqual(Request.Length, connection.Written);
        Assert.AreEqual(0, connection.Reads);
    }

    // A secure connection whose write (or flush) is refused with a chosen failure and whose read
    // throws a chosen exception, as a TLS connection does when the peer's alert and reset arrive
    // before the request is written.
    private class ResetRequestConnection(IOException writeFailure, IOException? readFailure) : IConnection
    {
        public bool Secure { get; init; } = true;

        public bool FailWrite { get; init; } = true;

        public bool FailFlush { get; init; }

        public int Reads { get; private set; }

        public int Written { get; private set; }

        public bool IsSecure => Secure;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            Reads++;
            return readFailure is null ? ValueTask.FromResult(0) : throw readFailure;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            if (FailWrite && !FailFlush)
            {
                throw writeFailure;
            }

            Written += buffer.Length;
            return ValueTask.CompletedTask;
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) =>
            FailFlush ? throw writeFailure : ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class ResetRequestStreamConnection(IOException writeFailure, IOException readFailure)
        : ResetRequestConnection(writeFailure, readFailure), IHttpStreamConnection
    {
        public ReadOnlyMemory<byte> TrailerBytes => default;

        public ValueTask EndRequestAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask ReadToEndAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public long TakeBodyBytesNotSent() => 0;

        public bool IsFailureWaiting => false;

        public int InterimHeadsReceived => 0;

        public Func<CancellationToken, ValueTask> FrameTakenWhileSending { get; set; } = static _ => ValueTask.CompletedTask;

        public HttpUploadTurns? Turns { get; set; }

        public ValueTask<bool> IsStoppedWhileWaitingAsync(Task held, CancellationToken cancellationToken) => ValueTask.FromResult(false);

        public void ThrowFailureAfterUpload()
        {
        }
    }
}
