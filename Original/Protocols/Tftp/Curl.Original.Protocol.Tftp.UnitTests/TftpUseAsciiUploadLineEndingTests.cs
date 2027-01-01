using System.Net;
using System.Text;
using Curl.Original.Protocol.Tftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Tftp;

/// <summary>
/// Pins which TFTP uploads have their line endings converted. Measured with curl 8.24.0 on
/// Linux (BL-7709): a <c>netascii</c> upload, asked for by <c>-B</c> or <c>;mode=netascii</c>,
/// sends each bare line feed as CRLF, and <c>-B</c> with <c>;mode=octet</c> does not. On
/// Windows the file is sent as it is.
/// </summary>
[TestClass]
public sealed class TftpUseAsciiUploadLineEndingTests
{
    private static readonly IPEndPoint ServerEndPoint = new(IPAddress.Loopback, 69);

    private static readonly IPEndPoint TransferEndPoint = new(IPAddress.Loopback, 50123);

    [TestMethod]
    [DataRow("tftp://h/f", true, true, "a\r\nb\r\n", DisplayName = "-B off Windows")]
    [DataRow("tftp://h/f;mode=netascii", false, true, "a\r\nb\r\n", DisplayName = ";mode=netascii off Windows")]
    [DataRow("tftp://h/f;mode=octet", true, true, "a\nb\n", DisplayName = "-B with ;mode=octet")]
    [DataRow("tftp://h/f", true, false, "a\nb\n", DisplayName = "-B on Windows")]
    public async Task ExecuteAsync_Upload_ConvertsLineEndingsWhereCurlDoes(string url, bool useAscii, bool convertsAsciiUploads, string sent)
    {
        var channel = new AcknowledgingDatagramChannel(ServerEndPoint, TransferEndPoint);
        var handler = new TftpProtocolHandler(new RecordingDatagramConnector(DatagramOpenResult.Opened(channel)))
        {
            ConvertsAsciiUploads = convertsAsciiUploads,
        };

        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            Upload = new MemoryStream("a\nb\n"u8.ToArray()),
            UseAscii = useAscii,
        });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(sent, Encoding.ASCII.GetString(channel.Payload.ToArray()));
    }
}
