using Curl.Cli;
using Curl.Console;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins that a connection one option group opened directly never serves a later group that asked for an extension's tunnel,
/// nor the other way round, though the two share the run's connection cache (ADR-1813, BL-7161): <c>URL --next --masque T URL</c>.
/// </summary>
[TestClass]
public sealed class PoolingAcrossExtensionConnectionsTests
{
    private static readonly ConnectTarget Target = new("origin.example", 443, true) { PoolScheme = "https" };

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(null, null, true)]
    [DataRow("--masque T", "--masque T", true)]
    [DataRow(null, "--masque T", false)]
    [DataRow("--masque T", null, false)]
    [DataRow("--wireguard a.conf", "--wireguard b.conf", false)]
    public async Task ConnectAsync_AfterAnotherGroupsConnection_ReusesItOnlyForTheSameExtensionConnection(string? first, string? second, bool isReused)
    {
        await using ConnectionCache run = new(TimeProvider.System);
        OpeningConnector opener = new();

        ConnectResult opened = await PoolOf(opener, run, first).ConnectAsync(Target, TestContext.CancellationToken);
        opened.Connection!.MarkReusable();
        await opened.Connection.DisposeAsync();
        ConnectResult next = await PoolOf(opener, run, second).ConnectAsync(Target, TestContext.CancellationToken);
        await next.Connection!.DisposeAsync();

        Assert.AreEqual(isReused, next.IsReused);
        Assert.AreEqual(isReused ? 1 : 2, opener.Opened);
    }

    private static PoolingConnector PoolOf(IConnector connector, ConnectionCache run, string? extensionConnection)
    {
        CommandLineOptions options = CommandLineParser.Parse(["https://origin.example/"], _ => true).Options!;
        return EngineComposition.CreatePoolingConnector(EasyOptionsFromCommandLine.ToolOptionsOf(options), EasyOptionsFromCommandLine.NetworkOf(options), EasyOptionsFromCommandLine.TlsOf(options), EasyOptionsFromCommandLine.HttpOf(options), EasyOptionsFromCommandLine.ProxyOf(options), EasyOptionsFromCommandLine.AuthenticationOf(options), connector, TimeProvider.System, run, extensionConnection: extensionConnection);
    }

    /// <summary>Opens a new silent connection for each connect and counts them.</summary>
    private sealed class OpeningConnector : IConnector
    {
        public int Opened { get; private set; }

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Opened++;
            return ValueTask.FromResult(ConnectResult.Connected(new SilentConnection()));
        }
    }

    private sealed class SilentConnection : IConnection
    {
        public bool IsSecure => true;

        public System.Net.EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
