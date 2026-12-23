using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Plugin;

/// <summary>EXT-263: a helper that answers without reading the upload is reported by its own message.</summary>
[TestClass]
public sealed class FitnessExt263Tests
{
    [TestMethod]
    [DataRow("error denied\n", "curl-proto-demo: denied")]
    [DataRow("ok\n", "Failure talking to curl-proto-demo: Broken pipe")]
    [DataRow("", "Failure talking to curl-proto-demo: Broken pipe")]
    [DataRow("error de\u001bnied\n", "curl-proto-demo: de\\x1Bnied")]
    public async Task Execute_HelperStopsReadingDuringTheUpload_ReportsItsReply(string reply, string message)
    {
        HelperProtocolHandler handler = new(new Dictionary<string, string> { ["demo"] = "curl-proto-demo" }, new ScriptedHelperProcessStarter(new UnreadUploadHelperProcess(reply)));

        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("demo://h/p"),
            Output = new MemoryStream(),
            PostData = new byte[] { 1 },
        });

        Assert.AreEqual((CurlExitCode.RecvError, message), (result.ExitCode, result.ErrorMessage));
    }

    // Reads the two command lines, then breaks the pipe on the upload.
    private sealed class UnreadUploadHelperProcess(string reply) : IHelperProcess
    {
        public Stream Input { get; } = new CommandLinesOnlyStream();

        public Stream Output { get; } = new MemoryStream(Encoding.UTF8.GetBytes("put\n\n" + reply));

        public Task<int> WaitForExitAsync(CancellationToken cancellationToken) => Task.FromResult(1);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class CommandLinesOnlyStream : MemoryStream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            buffer.Span[^1] == (byte)'\n' ? base.WriteAsync(buffer, cancellationToken) : throw new IOException("Broken pipe");
    }
}
