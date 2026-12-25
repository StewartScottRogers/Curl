using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins STD-351 (BL-6506): a status line with a NUL byte in it still reports its status code as
/// <c>%{http_code}</c> when the transfer fails, as curl 8.23.0 measured: <c>[200 8 0]</c> and
/// <c>curl: (8) Nul byte in header</c>.
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    public async Task ExecuteAsync_StatusLineWithANulByte_FailsWithExit8AndReportsItsCode()
    {
        TransferReport report = await ReportOfAsync("HTTP/1.1 200 O\0K\r\nContent-Length: 2\r\n\r\nok", CurlExitCode.WeirdServerReply);

        Assert.AreEqual(200, report.ResponseCode);
        Assert.AreEqual(0L, report.HeaderSize);
    }
}
