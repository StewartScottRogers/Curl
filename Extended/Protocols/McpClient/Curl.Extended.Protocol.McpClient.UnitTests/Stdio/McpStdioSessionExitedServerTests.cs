using System.Text;
using Curl.Extended.Protocol.McpClient.Client;
using Curl.Extended.Protocol.McpClient.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.McpClient.Stdio;

/// <summary>Checks that a write to a server that has exited ends as reading from one does, with exit 8 (EXT-347).</summary>
[TestClass]
public sealed class McpStdioSessionExitedServerTests
{
    private const string PingLine = """{"jsonrpc":"2.0","id":7,"method":"ping"}""" + "\n";

    [TestMethod]
    [DataRow(0, "")]
    [DataRow(1, "")]
    [DataRow(2, PingLine)]
    public async Task SendRequestAsync_WriteToAnExitedServerFails_ThrowsMcpServerExitedException(int writesBeforeExit, string serverOutput)
    {
        using ExitedServerProcess process = new(writesBeforeExit, serverOutput);
        await using McpStdioSession session = new(process, TimeProvider.System);

        var exception = await Assert.ThrowsExactlyAsync<McpServerExitedException>(
            () => session.SendRequestAsync(new McpRequestWriter().WriteListTools(cursor: null), CancellationToken.None));

        Assert.AreEqual("The MCP server exited before it answered request 1.", exception.Message);
        Assert.IsInstanceOfType<IOException>(exception.InnerException);
        Assert.AreEqual(CurlExitCode.WeirdServerReply, McpProtocolHandler.ExitCodeOf(exception));
    }

    [TestMethod]
    public async Task SendMessageAsync_WriteToAnExitedServerFails_ThrowsMcpServerExitedException()
    {
        using ExitedServerProcess process = new(0, string.Empty);
        await using McpStdioSession session = new(process, TimeProvider.System);

        var exception = await Assert.ThrowsExactlyAsync<McpServerExitedException>(
            () => session.SendMessageAsync("{}"u8.ToArray(), CancellationToken.None));

        Assert.AreEqual("The MCP server exited before it read a message.", exception.Message);
    }

    /// <summary>A server that exits after <paramref name="writesBeforeExit"/> writes, so the next one finds a broken pipe.</summary>
    private sealed class ExitedServerProcess(int writesBeforeExit, string serverOutput) : IMcpServerProcess
    {
        public Stream StandardInput { get; } = new BrokenPipeStream(writesBeforeExit);

        public Stream StandardOutput { get; } = new MemoryStream(Encoding.UTF8.GetBytes(serverOutput));

        public Stream? StandardError => null;

        public Task WaitForExitAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public void Kill() => throw new InvalidOperationException("The server has already exited.");

        public void Dispose()
        {
            StandardInput.Dispose();
            StandardOutput.Dispose();
        }
    }

    private sealed class BrokenPipeStream(int writesBeforeExit) : MemoryStream
    {
        private int writes;

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            writes++ < writesBeforeExit ? ValueTask.CompletedTask : ValueTask.FromException(new IOException("Broken pipe"));
    }
}
