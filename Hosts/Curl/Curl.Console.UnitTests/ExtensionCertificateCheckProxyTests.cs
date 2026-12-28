using System.Text;
using Curl.Cli;
using Curl.Core;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Extension.Abstractions.Connection;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins ADR-2004 (BL-7470): the lookups a certificate check makes go through the proxy the option group selects for the server
/// it asks, whichever way the proxy is given, and none leaves through curl's datagram connector.
/// </summary>
[TestClass]
public sealed class ExtensionCertificateCheckProxyTests
{
    private static readonly Uri Resolver = new("https://192.0.2.53:53/");

    [TestMethod]
    [DataRow("-x http://proxy.example:1080 https://a.test/", "", ProxyKind.Http)]
    [DataRow("-p -x http://proxy.example:1080 https://a.test/", "", ProxyKind.Http)]
    [DataRow("-x https://proxy.example:1080 https://a.test/", "", ProxyKind.Https)]
    [DataRow("--socks4 proxy.example:1080 https://a.test/", "", ProxyKind.Socks4)]
    [DataRow("--socks4a proxy.example:1080 https://a.test/", "", ProxyKind.Socks4a)]
    [DataRow("--socks5 proxy.example:1080 https://a.test/", "", ProxyKind.Socks5)]
    [DataRow("-x socks5h://proxy.example:1080 https://a.test/", "", ProxyKind.Socks5Hostname)]
    [DataRow("--preproxy socks5://proxy.example:1080 https://a.test/", "", ProxyKind.Socks5)]
    [DataRow("https://a.test/", "https_proxy=http://proxy.example:1080", ProxyKind.Http)]
    [DataRow("https://a.test/", "ALL_PROXY=socks5h://proxy.example:1080", ProxyKind.Socks5Hostname)]
    [DataRow("imaps://a.test/", "imaps_proxy=socks5://proxy.example:1080", ProxyKind.Socks5)]
    [DataRow("--ssl-reqd ftp.a.test/", "ftp_proxy=http://proxy.example:1080", ProxyKind.Http)]
    [DataRow("https://a.test/", "", null)]
    [DataRow("https://a.test/", "ftp_proxy=http://proxy.example:1080", null)]
    [DataRow("--noproxy 192.0.2.53 -x http://proxy.example:1080 https://a.test/", "", null)]
    [DataRow("https://a.test/", "https_proxy=http://proxy.example:1080 NO_PROXY=192.0.2.53", null)]
    public void ExtensionCertificateCheckHooksOf_AProxyGivenAnyWay_LendsTheCheckItForTheServerItAsks(string arguments, string environment, ProxyKind? expected)
    {
        Dictionary<string, string> variables = environment.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(pair => pair.Split('=', 2)).ToDictionary(pair => pair[0], pair => pair[1]);
        SelectorTakingCheck check = new();

        _ = CurlComposition.ExtensionCertificateCheckHooksOf(CommandLineParser.Parse(arguments.Split(' '), _ => true).Options!, [_ => check], new ProxySelector(name => variables.GetValueOrDefault(name)));

        Assert.IsTrue(check.GivenSelector!(Resolver, out ProxyEndpoint? proxy, out _));
        Assert.AreEqual(expected, proxy?.Kind);
        Assert.AreEqual(expected is null ? null : 1080, proxy?.Port);
    }

    [TestMethod]
    public async Task RunAsync_DaneWithAProxyThatIsNotThere_NamesTheProxyAndSendsNoDatagram()
    {
        MemoryStream standardError = new();
        ScriptedConnector server = new([]);
        RecordingDatagramConnector curlDatagrams = new(CurlExitCode.CouldntConnect, "unused");

        int exitCode = await CurlComposition.CreateRunner(
                new MemoryStream(),
                standardError,
                new MemoryStream(),
                new ChainReportingConnector(server),
                curlDatagrams,
                extensionOptions: [Curl.Extension.Dane.DaneExtension.Option])
            .RunAsync(["-sS", "-x", $"http://127.0.0.1:{UnusedLoopbackPort()}", "--dane", "192.0.2.53", "https://example.test:20603/"]);

        Assert.AreEqual(60, exitCode);
        Assert.StartsWith("curl: (60) DANE: the resolver 192.0.2.53 gave no usable answer for _20603._tcp.example.test's TLSA records through the proxy 127.0.0.1:", Encoding.UTF8.GetString(standardError.ToArray()));
        Assert.IsEmpty(curlDatagrams.Opens);
        Assert.IsEmpty(server.Written);
    }

    private static int UnusedLoopbackPort()
    {
        using System.Net.Sockets.TcpListener listener = new(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        return ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
    }

    private sealed class SelectorTakingCheck : ICertificateCheckHook
    {
        public ExtensionOption Option { get; } = new("test-check", ExtensionOptionArgument.None, "Test check");

        public EndpointProxySelector? GivenSelector { get; private set; }

        public void LookUpThroughProxyOf(EndpointProxySelector selectProxy) => GivenSelector = selectProxy;

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken) =>
            throw new AssertFailedException("Nothing is checked.");
    }

    // Reports the chain a TLS connect curl accepted would, over the scripted server's connection.
    private sealed class ChainReportingConnector(ScriptedConnector inner) : IConnector
    {
        public async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            ConnectResult.Connected((await inner.ConnectAsync(target, cancellationToken)).Connection!, null, peerCertificates: [new byte[] { 0x30, 0x01 }]);
    }
}
