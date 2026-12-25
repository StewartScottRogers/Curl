using System.Net;
using System.Text;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins that what an <c>mcp+stdio://</c> server writes to its standard error goes where <c>--stderr</c> points, and is
/// left on the process's standard error without the option (BL-7351). The server is a stand-in the run's process
/// starter gives: one started with its standard error piped writes there, any other to <see cref="processStandardError" />.
/// </summary>
[TestClass]
public sealed class McpStdioStandardErrorRedirectTests
{
    private const string ServerLog = "server: ready\n";
    private const string ServerOutput =
        "{\"jsonrpc\":\"2.0\",\"id\":1,\"result\":{\"protocolVersion\":\"2025-06-18\",\"capabilities\":{\"tools\":{}},\"serverInfo\":{\"name\":\"s\",\"version\":\"1\"}}}\n"
        + "{\"jsonrpc\":\"2.0\",\"id\":2,\"result\":{\"tools\":[{\"name\":\"add\",\"inputSchema\":{}}]}}\n";

    private readonly MemoryStream standardOutput = new();
    private readonly MemoryStream standardError = new();
    private readonly MemoryStream processStandardError = new();
    private string directory = string.Empty;

    [TestInitialize]
    public void CreateDirectory() => directory = Directory.CreateTempSubdirectory("curl-mcp-stderr-").FullName;

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(directory, recursive: true);

    [TestMethod]
    public async Task RunAsync_StandardErrorRedirectedToAFile_WritesTheServersStandardErrorThere()
    {
        var file = Path.Combine(directory, "stderr.txt");

        await RunAsync("--stderr", file);

        Assert.AreEqual(ServerLog, await File.ReadAllTextAsync(file));
        Assert.AreEqual(0, processStandardError.Length);
        Assert.AreEqual(0, standardError.Length);
    }

    [TestMethod]
    public async Task RunAsync_StandardErrorRedirectedToStandardOutput_WritesTheServersStandardErrorThere()
    {
        await RunAsync("--stderr", "-");

        Assert.Contains(ServerLog, Encoding.UTF8.GetString(standardOutput.ToArray()));
        Assert.AreEqual(0, processStandardError.Length);
    }

    [TestMethod]
    public async Task RunAsync_StandardErrorNotRedirected_LeavesTheServersStandardErrorOnTheProcesss()
    {
        await RunAsync();

        Assert.AreEqual(ServerLog, Encoding.UTF8.GetString(processStandardError.ToArray()));
        Assert.AreEqual(0, standardError.Length);
    }

    private async Task RunAsync(params string[] options)
    {
        var exitCode = await InProcessCurl.RunAsync(
            ["-sS", .. options, "mcp+stdio://localhost/server"],
            standardOutput,
            standardError,
            Stream.Null,
            new ScriptedTcpDialer(new ScriptedConnector([])),
            new NoHostDnsResolver(),
            new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"),
            _ => null,
            TimeProvider.System,
            new LoggingServerStarter(processStandardError));

        Assert.AreEqual(0, exitCode, Encoding.UTF8.GetString(standardError.ToArray()));
    }

    private sealed class NoHostDnsResolver : IDnsResolver
    {
        public ValueTask<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class LoggingServerStarter(Stream inherited) : IExtensionProcessStarter
    {
        public string? ReadEnvironmentVariable(string name) => null;

        public IExtensionProcess Start(string program, IReadOnlyList<string> arguments)
        {
            inherited.Write(Encoding.UTF8.GetBytes(ServerLog));
            return new LoggingServer(null);
        }

        public IExtensionProcess StartWithStandardErrorPiped(string program, IReadOnlyList<string> arguments) =>
            new LoggingServer(new MemoryStream(Encoding.UTF8.GetBytes(ServerLog)));
    }

    private sealed class LoggingServer(Stream? standardError) : IExtensionProcess
    {
        public Stream StandardInput { get; } = new MemoryStream();

        public Stream StandardOutput { get; } = new MemoryStream(Encoding.UTF8.GetBytes(ServerOutput));

        public Stream? StandardError => standardError;

        public Task<int> WaitForExitAsync(CancellationToken cancellationToken) => Task.FromResult(0);

        public void Kill()
        {
        }

        public void Dispose()
        {
        }
    }
}
