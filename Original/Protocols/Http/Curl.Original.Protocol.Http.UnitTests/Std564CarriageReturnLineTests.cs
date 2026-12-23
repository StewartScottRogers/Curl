using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>STD-564 (BL-7047): curl writes a refused carriage return's message as a <c>-v</c> line.</summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    public async Task ExecuteAsync_CarriageReturnInsideAHeaderLine_WritesCurlsVerboseLine()
    {
        ScriptedConnection connection = Connection("HTTP/1.1 200 OK\r\nX: a\rb\r\nContent-Length: 0\r\n\r\n", 65536);
        RecordingTransferEvents events = new();

        TransferResult result = await Handler(QueueConnector.For(connection)).ExecuteAsync(ReuseContext(events));

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        CollectionAssert.Contains(events.Info, "Carriage return found in header");
    }
}
