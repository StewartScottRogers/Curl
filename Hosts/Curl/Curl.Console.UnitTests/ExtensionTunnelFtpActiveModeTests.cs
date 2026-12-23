using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Connection;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>Pins ADR-1829 (BL-7240): <c>-P</c> under a tunnel ends with exit 30 naming both options, and the server gets no <c>EPRT</c> or <c>PORT</c>.</summary>
[TestClass]
public sealed class ExtensionTunnelFtpActiveModeTests
{
    private static readonly ExtensionOption TunnelOption = new("test-tunnel", ExtensionOptionArgument.None, "Test tunnel");

    private readonly MemoryStream standardError = new();
    private readonly ScriptedConnector tunnel = new([Encoding.ASCII.GetBytes("220 ready\r\n331 password\r\n230 in\r\n257 \"/\"\r\n200 OK\r\n200 OK\r\n")]);

    [TestMethod]
    [DataRow(true, DisplayName = "the dialing runner")]
    [DataRow(false, DisplayName = "the in-memory runner")]
    public async Task RunAsync_FtpPortBesideATunnel_ExitsThirtyNamingBothOptionsAndAnnouncesNoPort(bool isDialing)
    {
        RecordingDatagramConnector datagrams = new(CurlExitCode.CouldntConnect, "unused");
        ScriptedConnector curlServer = new([]);
        CurlCommandRunner runner = isDialing
            ? CurlComposition.CreateRunner(new MemoryStream(), standardError, new MemoryStream(), new ScriptedTcpDialer(curlServer), new LoopbackDnsResolver(), datagrams, extensionOptions: [TunnelOption], extensionConnectionHookActivators: [Activated])
            : CurlComposition.CreateRunner(new MemoryStream(), standardError, new MemoryStream(), curlServer, datagrams, extensionOptions: [TunnelOption], extensionConnectionHookActivators: [Activated]);

        int exitCode = await runner.RunAsync(["-sS", "--test-tunnel", "-P", "127.0.0.1", "ftp://192.0.2.1/f"]);

        string sent = Encoding.Latin1.GetString(tunnel.Written);
        Assert.AreEqual(30, exitCode);
        Assert.AreEqual("curl: (30) --test-tunnel cannot be used with --ftp-port (-P): the server would have to connect back outside the tunnel\n", Encoding.UTF8.GetString(standardError.ToArray()).ReplaceLineEndings("\n"));
        Assert.Contains("PASS ", sent);
        Assert.DoesNotContain("EPRT", sent);
        Assert.DoesNotContain("PORT", sent);
        Assert.IsEmpty(curlServer.Written);
    }

    private IConnectionHook? Activated(ExtensionOptionValues values) => values.IsGiven(TunnelOption) ? new TunnelHook(tunnel) : null;

    private sealed class TunnelHook(IConnector connector) : IConnectionHook
    {
        public ExtensionOption Option => TunnelOption;

        public IConnector ConnectorOver(IConnector curlConnector) => connector;
    }
}
