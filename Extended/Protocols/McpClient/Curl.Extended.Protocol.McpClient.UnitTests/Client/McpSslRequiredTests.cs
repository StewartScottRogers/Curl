using System.Net;
using Curl.Extended.Protocol.McpClient.Stdio;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.McpClient.Client;

/// <summary>Checks that <c>--ssl-reqd</c> never lets a cleartext scheme send anything (ADR-1704, EXT-264).</summary>
[TestClass]
public sealed class McpSslRequiredTests
{
    [TestMethod]
    [DataRow("mcp://h/mcp", "Requested SSL level failed: mcp:// cannot give the TLS --ssl-reqd requires; use mcps://")]
    public async Task ExecuteAsync_SslReqdOnACleartextScheme_FailsWithExit64BeforeConnecting(string url, string message)
    {
        CountingFailingConnector connector = new();

        TransferResult result = await RunAsync(connector, url, TransportSecurityLevel.Required);

        Assert.AreEqual(CurlExitCode.UseSslFailed, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        Assert.AreEqual(0, connector.Connects);
    }

    [TestMethod]
    public async Task ExecuteAsync_SslOnlyTriedOnACleartextScheme_GoesOnToConnect()
    {
        CountingFailingConnector connector = new();

        TransferResult result = await RunAsync(connector, "mcp://h/mcp", TransportSecurityLevel.Try);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(1, connector.Connects);
    }

    [TestMethod]
    public async Task ExecuteAsync_SslReqdOnTheTlsScheme_GoesOnToConnect()
    {
        CountingFailingConnector connector = new();

        TransferResult result = await RunAsync(connector, "mcps://h/mcp", TransportSecurityLevel.Required);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(1, connector.Connects);
    }

    private static async Task<TransferResult> RunAsync(IConnector connector, string url, TransportSecurityLevel sslLevel) =>
        await new McpProtocolHandler(connector, new NeverStartingProcessStarter()).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            PostData = "{\"name\":\"add\"}"u8.ToArray(),
            Credentials = new NetworkCredential("bob", "bpw"),
            SslLevel = sslLevel,
        });

    private sealed class CountingFailingConnector : IConnector
    {
        public int Connects { get; private set; }

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Connects++;
            return ValueTask.FromResult(ConnectResult.Failed(CurlExitCode.CouldntConnect, "no server"));
        }
    }

    // mcp+stdio:// opens no connection; a remote host names no program, so this ends before anything starts.
    [TestMethod]
    public async Task ExecuteAsync_SslReqdOnStdio_IsNotRefusedForIt()
    {
        TransferResult result = await RunAsync(new CountingFailingConnector(), "mcp+stdio://elsewhere/server", TransportSecurityLevel.Required);

        Assert.AreNotEqual(CurlExitCode.UseSslFailed, result.ExitCode);
    }

    private sealed class NeverStartingProcessStarter : IMcpServerProcessStarter
    {
        public IMcpServerProcess Start(string command, IReadOnlyList<string> arguments, bool pipesStandardError) => throw new InvalidOperationException();
    }
}
