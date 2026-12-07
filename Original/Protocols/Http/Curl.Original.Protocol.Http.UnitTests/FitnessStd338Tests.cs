using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins an HTTP/3 connection the server closes in the middle of a response keeping the head and the body
/// already received - the status is reported, the bytes are written - before the transfer fails with exit 56,
/// as curl 8.23.0 does (BL-6492, fitness finding STD-338).
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    private const string Http3DrainingMessage = "ngtcp2_conn_writev_stream returned error: ERR_DRAINING";

    [TestMethod]
    public async Task ExecuteAsync_Http3ConnectionClosedMidResponse_KeepsTheHeadAndTheBodyAlreadyReceived()
    {
        byte[] body = Encoding.ASCII.GetBytes(new string('x', 1000));
        FakeMultiplexedStream stream = new(0, Http3Response(Http3Head("200", ("content-length", "2000")), Http3Data(Encoding.ASCII.GetString(body))))
        {
            EndException = new MultiplexedConnectionFailedException(CurlExitCode.RecvError, Http3DrainingMessage),
        };
        using MemoryStream output = new();

        Diagnostics.Arrange("response", "200, content-length 2000, 1000 bytes, then the connection is closed");
        TransferResult result = await Handler(QuicConnector(new FakeMultiplexedConnection(stream)))
            .ExecuteAsync(Http3Context("https://example.com/", output));

        WriteResult(result);
        Diagnostics.Assert("exit code", CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(Http3DrainingMessage, result.ErrorMessage);
        Diagnostics.Assert("status", 200, result.Report!.ResponseCode);
        Assert.AreEqual(200, result.Report!.ResponseCode);
        Diagnostics.Assert("bytes written", 1000L, output.Length);
        CollectionAssert.AreEqual(body, output.ToArray());
        Assert.AreEqual(1000L, result.BytesTransferred);
    }
}
