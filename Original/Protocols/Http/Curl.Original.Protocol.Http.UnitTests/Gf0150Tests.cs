namespace Curl.Original.Protocol.Http;

/// <summary>
/// Gap finding GF-0150 (BL-6849, upstream test2111): a head line after the status line that starts with a
/// carriage return and is not exactly a carriage return and line feed fails with exit 8,
/// <c>Invalid header termination</c>, as curl 8.24.0 does, before it looks for a NUL byte or another carriage return.
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    [DataRow("HTTP/1.1 200 OK\r\n\rX-Bad: hello\r\n\r\n", DisplayName = "carriage return then a header")]
    [DataRow("HTTP/1.1 200 OK\r\n\rX-Bad: he\0llo\r\n\r\n", DisplayName = "carriage return then a header holding a NUL byte")]
    [DataRow("HTTP/1.1 200 OK\r\n\r\r\n\r\n", DisplayName = "carriage return then a carriage return and line feed")]
    public async Task ExecuteAsync_HeaderLineStartingWithCarriageReturn_FailsWithInvalidHeaderTermination(string response)
    {
        await AssertWeirdHeaderLineAsync(response, "", "Invalid header termination", ["< HTTP/1.1 200 OK\r\n"]);
    }
}
