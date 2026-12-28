using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins STD-637 (BL-7500) under <c>-v</c>: a form part that cannot be read ends the transfer with its message as an info
/// line before the connection's end, as curl 8.24.0 writes <c>* read error getting mime data</c> on Windows and Linux;
/// a file that fails without a message writes no such line.
/// </summary>
[TestClass]
public sealed class FitnessStd637Tests
{
    private const string ReadFailed = "read error getting mime data";

    [TestMethod]
    [DataRow(ReadFailed, true)]
    [DataRow("", false)]
    public async Task ExecuteAsync_FormReadFails_ReportsItsMessageAsAnInfoLine(string message, bool isReported)
    {
        FailingReadStream form = new("abc"u8.ToArray(), 65536, new RequestBodyReadFailedException(message));
        QueueConnector connector = new(ConnectResult.Connected(new ScriptedConnection([], 65536), null, connectionNumber: 0));
        RecordingTransferEvents events = new();

        TransferResult result = await new HttpProtocolHandler(connector, new ScriptedAuthenticator(null, null)).ExecuteAsync(
            new TransferContext
            {
                Url = CurlUrl.Parse("http://127.0.0.1:18637/"),
                Output = new MemoryStream(),
                Http = new HttpRequestOptions { Body = new StreamBody(form, 10, "multipart/form-data; boundary=B") },
                Events = events,
            });

        Assert.AreEqual(CurlExitCode.ReadError, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        Assert.AreEqual(isReported, events.Info.Contains(ReadFailed));
        Assert.DoesNotContain(string.Empty, events.Info);
    }
}
