using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Plugin;

/// <summary>EXT-263 (BL-7287): a helper that ends before reading even <c>capabilities</c> is reported by its own message.</summary>
[TestClass]
public sealed class HelperBrokenInputTests
{
    [TestMethod]
    [DataRow("put\nget\n\nerror denied\n", CurlExitCode.RecvError, "curl-proto-demo: denied", 3)]
    [DataRow("put\nget\n\nok\n", CurlExitCode.RecvError, "Failure talking to curl-proto-demo: Broken pipe", 3)]
    [DataRow("", CurlExitCode.RecvError, "curl-proto-demo exited with status 3", 3)]
    [DataRow("", CurlExitCode.WeirdServerReply, "curl-proto-demo closed its output before ending its capabilities", 0)]
    public async Task Execute_HelperInputBrokenFromTheStart_ReportsWhatTheHelperSaid(string reply, CurlExitCode exitCode, string message, int helperStatus)
    {
        HelperProtocolHandler handler = new(new Dictionary<string, string> { ["demo"] = "curl-proto-demo" }, new ScriptedHelperProcessStarter(new EndedHelperProcess(reply, helperStatus)));

        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("demo://h/p"),
            Output = new MemoryStream(),
            PostData = new byte[] { 1 },
        });

        Assert.AreEqual((exitCode, message), (result.ExitCode, result.ErrorMessage));
    }

    // A helper that wrote its answer and ended without reading: every write to it breaks the pipe.
    private sealed class EndedHelperProcess(string reply, int status) : IHelperProcess
    {
        public Stream Input { get; } = new BrokenPipeStream();

        public Stream Output { get; } = new MemoryStream(Encoding.UTF8.GetBytes(reply));

        public Task<int> WaitForExitAsync(CancellationToken cancellationToken) => Task.FromResult(status);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class BrokenPipeStream : MemoryStream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new IOException("Broken pipe");
    }
}
