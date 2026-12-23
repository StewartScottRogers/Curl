using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Extension.Abstractions.Connection;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins ADR-1828 (BL-7238): the DNS queries <c>--dane</c> makes, which name the server, go through the option group's tunnel
/// and fail the transfer when the tunnel cannot carry them; none leaves through curl's own connector or datagram connector.
/// </summary>
[TestClass]
public sealed class ExtensionCertificateCheckTunnelTests
{
    private static readonly ExtensionOption TunnelOption = new("test-tunnel", ExtensionOptionArgument.None, "Test tunnel");

    private readonly MemoryStream standardError = new();
    private readonly RecordingDatagramConnector curlDatagrams = new(CurlExitCode.CouldntConnect, "unused");
    private readonly ScriptedConnector curlServer = new([]);
    private readonly TunnelConnector tunnel = new();

    [TestMethod]
    public async Task RunAsync_DaneBesideATunnelInTheDialingRunner_AsksTheResolverThroughTheTunnelAndRefuses()
    {
        int exitCode = await CurlComposition.CreateRunner(
                new MemoryStream(),
                standardError,
                new MemoryStream(),
                new ScriptedTcpDialer(curlServer),
                new LoopbackDnsResolver(),
                curlDatagrams,
                extensionOptions: [TunnelOption, Curl.Extension.Dane.DaneExtension.Option],
                extensionConnectionHookActivators: [Activated])
            .RunAsync(["-sS", "--test-tunnel", "--dane", "192.0.2.53", "https://example.test:20603/"]);

        AssertTheLookupWentThroughTheTunnelOnly(exitCode);
    }

    [TestMethod]
    public async Task RunAsync_DaneBesideATunnelInTheInMemoryRunner_AsksTheResolverThroughTheTunnelAndRefuses()
    {
        int exitCode = await CurlComposition.CreateRunner(
                new MemoryStream(),
                standardError,
                new MemoryStream(),
                curlServer,
                curlDatagrams,
                extensionOptions: [TunnelOption, Curl.Extension.Dane.DaneExtension.Option],
                extensionConnectionHookActivators: [Activated])
            .RunAsync(["-sS", "--test-tunnel", "--dane", "192.0.2.53", "https://example.test:20603/"]);

        AssertTheLookupWentThroughTheTunnelOnly(exitCode);
    }

    private void AssertTheLookupWentThroughTheTunnelOnly(int exitCode)
    {
        Assert.AreEqual(60, exitCode);
        Assert.StartsWith("curl: (60) DANE: the resolver 192.0.2.53 gave no usable answer for _20603._tcp.example.test's TLSA records\n", Encoding.UTF8.GetString(standardError.ToArray()).ReplaceLineEndings("\n"));
        Assert.AreEqual("example.test:20603", tunnel.Targets[0]);
        Assert.IsTrue(tunnel.Targets.Skip(1).Any());
        Assert.IsTrue(tunnel.Targets.Skip(1).All(target => target == "192.0.2.53:53"));
        Assert.IsEmpty(curlServer.Written);
        Assert.IsEmpty(curlDatagrams.Opens);
    }

    private IConnectionHook? Activated(ExtensionOptionValues values) => values.IsGiven(TunnelOption) ? new TunnelHook(tunnel) : null;

    private sealed class TunnelHook(IConnector connector) : IConnectionHook
    {
        public ExtensionOption Option => TunnelOption;

        public IConnector ConnectorOver(IConnector curlConnector) => connector;
    }

    // Reaches the server, reporting a chain curl accepted, and refuses the resolver.
    private sealed class TunnelConnector : IConnector
    {
        private static readonly IReadOnlyList<ReadOnlyMemory<byte>> Chain = [new byte[] { 0x30, 0x01 }];

        public List<string> Targets { get; } = [];

        public async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Targets.Add($"{target.Host}:{target.Port}");
            return target.UseTls
                ? ConnectResult.Connected((await new ScriptedConnector([]).ConnectAsync(target, cancellationToken)).Connection!, null, peerCertificates: Chain)
                : ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused by the test");
        }
    }
}
