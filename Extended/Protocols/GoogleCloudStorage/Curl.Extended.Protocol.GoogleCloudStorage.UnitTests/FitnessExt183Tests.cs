using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.GoogleCloudStorage.Client;

/// <summary>Pins the fix for fitness finding EXT-183: a <c>gs://</c> transfer whose TLS connection ends without the server's <c>close_notify</c> fails with exit 56 and the TLS build's text, not exit 2.</summary>
[TestClass]
public sealed class FitnessExt183Tests
{
    private const string BuildText = "schannel: server closed abruptly (missing close_notify)";

    [TestMethod]
    public async Task ExecuteAsync_ContentLengthBodyEndsWithoutCloseNotify_FailsWithExit56AndKeepsTheBytesRead()
    {
        QueuedGcsConnector connector = new("HTTP/1.1 200 OK\r\nContent-Length: 1000\r\n\r\nhundred") { FailureAtEnd = new MissingCloseNotifyException(BuildText) };
        MemoryStream output = new();

        TransferResult result = await RunAsync(connector, output);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(BuildText, result.ErrorMessage);
        Assert.AreEqual(7, output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_HeadEndsWithoutCloseNotify_FailsWithExit56()
    {
        QueuedGcsConnector connector = new("HTTP/1.1 200 OK\r\n") { FailureAtEnd = new MissingCloseNotifyException(BuildText) };

        TransferResult result = await RunAsync(connector, new MemoryStream());

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(BuildText, result.ErrorMessage);
    }

    private static async Task<TransferResult> RunAsync(QueuedGcsConnector connector, Stream output)
    {
        GcsProtocolHandler handler = new(connector, name => name == "STORAGE_EMULATOR_HOST" ? "https://localhost:4443" : null);
        return await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("gs://bkt/short"),
            Output = output,
            TimeProvider = new FixedTimeProvider(),
        });
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }
}
