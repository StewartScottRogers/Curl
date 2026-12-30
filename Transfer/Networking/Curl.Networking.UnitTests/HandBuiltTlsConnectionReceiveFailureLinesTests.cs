using System.Net.Sockets;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins the <c>-v</c> lines a <see cref="HandBuiltTlsConnection" /> read that meets a socket error carries: Schannel's line
/// in the Schannel build, <c>SSL_read</c>'s and a later <c>SSL_write</c>'s in the OpenSSL build (measured with curl 8.24.0,
/// BL-7597).
/// </summary>
[TestClass]
public sealed class HandBuiltTlsConnectionReceiveFailureLinesTests
{
    [TestMethod]
    public async Task ReadAsync_SchannelBuildSocketReset_CarriesSchannelsReceiveLine()
    {
        var reset = Reset();

        var failure = await ReadFailingWithAsync<TlsReceiveResetException>(reset, matchesOpenSslBuild: false);

        CollectionAssert.AreEqual((string[])["schannel: recv returned error 56"], failure.VerboseLines.ToArray());
        Assert.IsEmpty(failure.RefusedSendVerboseLines);
        Assert.AreSame(reset.InnerException, failure.InnerException);
    }

    [TestMethod]
    public async Task ReadAsync_OpenSslBuildSocketReset_CarriesSslReadsAndSslWritesLines()
    {
        var reset = Reset();
        var socketError = (SocketException)reset.InnerException!;

        var failure = await ReadFailingWithAsync<TlsReceiveResetException>(reset, matchesOpenSslBuild: true);

        CollectionAssert.AreEqual(
            (string[])[$"OpenSSL SSL_read: {socketError.Message}, errno {socketError.NativeErrorCode}"], failure.VerboseLines.ToArray());
        CollectionAssert.AreEqual(
            (string[])["OpenSSL SSL_write: OpenSSL/3.5.5: error:80000020:system library::Broken pipe, errno 32"],
            failure.RefusedSendVerboseLines.ToArray());
        Assert.IsNull(failure.RefusedSendRecordHeader, "nothing is traced");
    }

    [TestMethod]
    [DataRow(0x0304, "170303001E", DisplayName = "TLS 1.3")]
    [DataRow(0x0303, "1703030025", DisplayName = "TLS 1.2")]
    public async Task ReadAsync_TracedOpenSslBuildSocketReset_CarriesTheHeaderOfTheRecordCurlTriesToSend(int wireVersion, string expected)
    {
        var connection = new HandBuiltTlsConnection(new FailingReadStream(Reset()), new StallingConnection(), null, string.Empty, matchesOpenSslBuild: true)
        {
            TraceEvents = new RecordingTransferEvents(),
            TraceWireVersion = wireVersion,
        };

        var failure = await Assert.ThrowsExactlyAsync<TlsReceiveResetException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));

        var header = failure.RefusedSendRecordHeader!;
        Assert.AreEqual((expected, true, wireVersion, TlsContentType.RecordHeader), (Convert.ToHexString(header.Bytes.Span), header.Sent, header.ProtocolVersion, header.ContentType));
    }

    [TestMethod]
    public async Task ReadAsync_AnErrorThatIsNoSocketError_EscapesAsItIs()
    {
        var error = new IOException("not a socket error");

        var failure = await ReadFailingWithAsync<IOException>(error, matchesOpenSslBuild: true);

        Assert.AreSame(error, failure);
    }

    private static IOException Reset() => new("reset", new SocketException((int)SocketError.ConnectionReset));

    private static async Task<TException> ReadFailingWithAsync<TException>(IOException error, bool matchesOpenSslBuild)
        where TException : Exception
    {
        var connection = new HandBuiltTlsConnection(new FailingReadStream(error), new StallingConnection(), null, string.Empty, matchesOpenSslBuild);
        return await Assert.ThrowsExactlyAsync<TException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));
    }

    private sealed class FailingReadStream(IOException error) : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => throw error;
    }
}
