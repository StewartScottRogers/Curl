using System.Net;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins <see cref="TcpConnector" /> to naming a proxy that is typed in Unicode and does not resolve by its
/// punycode form, in the exit 5 message and the <c>-v</c> lines, as curl 8.24.0 does (BL-6801, measured:
/// <c>-x http://bücher.example http://example.invalid/</c> is <c>curl: (5) Could not resolve proxy:
/// xn--bcher-kva.example</c>).
/// </summary>
[TestClass]
public sealed class ProxyUnicodeNameResolutionFailureTests
{
    private const string UnicodeHost = "bücher.example";

    private const string PunycodeHost = "xn--bcher-kva.example";

    [TestMethod]
    public async Task ConnectAsync_ToAForwardProxyTypedInUnicode_NamesItsPunycodeForm()
    {
        Utf8Locale.RequireToConvertUnicodeHostNames();

        var events = new RecordingTransferEvents();

        var result = await ConnectAsync(new ConnectTarget(UnicodeHost, 3128, UseTls: false) { PoolScheme = "http", IsForwardProxy = true, Events = events }, UnicodeHost);

        Assert.AreEqual(CurlExitCode.CouldntResolveProxy, result.ExitCode);
        Assert.AreEqual($"Could not resolve proxy: {PunycodeHost}", result.ErrorMessage);
        CollectionAssert.Contains(events.Infos.ToList(), $"Could not resolve: {PunycodeHost}:3128");
    }

    [TestMethod]
    public async Task ConnectAsync_ThroughASocks5ProxyTypedInUnicode_NamesItsPunycodeForm()
    {
        Utf8Locale.RequireToConvertUnicodeHostNames();

        var target = new ConnectTarget("x", 80, UseTls: false) { Proxy = new ProxyEndpoint(ProxyKind.Socks5, UnicodeHost, 1080, null) };

        var result = await ConnectAsync(target, UnicodeHost);

        Assert.AreEqual(CurlExitCode.CouldntResolveProxy, result.ExitCode);
        Assert.AreEqual($"Could not resolve proxy: {PunycodeHost}", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ConnectAsync_ToAForwardProxyTypedInPunycode_NamesItAsTyped()
    {
        var result = await ConnectAsync(new ConnectTarget(PunycodeHost, 3128, UseTls: false) { PoolScheme = "http", IsForwardProxy = true }, PunycodeHost);

        Assert.AreEqual($"Could not resolve proxy: {PunycodeHost}", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ConnectAsync_ToAForwardProxyWhoseNameIDNACannotConvert_NamesItAsTyped()
    {
        const string unconvertible = "bü cher.example";

        var result = await ConnectAsync(new ConnectTarget(unconvertible, 3128, UseTls: false) { PoolScheme = "http", IsForwardProxy = true }, unconvertible);

        Assert.AreEqual($"Could not resolve proxy: {unconvertible}", result.ErrorMessage);
    }

    private static async Task<ConnectResult> ConnectAsync(ConnectTarget target, string hostWithNoAddress)
    {
        var resolver = new FakeDnsResolver(IPAddress.Parse("192.0.2.30")) { HostsWithNoAddress = new HashSet<string> { hostWithNoAddress } };
        var connector = new TcpConnector(resolver, new FakeTcpDialer(), new FakeTlsProvider(), new ManualTimeProvider());

        return await connector.ConnectAsync(target, CancellationToken.None);
    }

    private sealed class RecordingTransferEvents : ITransferEvents
    {
        public List<string> Infos { get; } = [];

        public void ReportInfo(string text) => Infos.Add(text);

        public void ReportConnectionOpened(ConnectionOpenedEvent opened)
        {
        }

        public void ReportConnectionReused(ConnectionReusedEvent reused)
        {
        }

        public void ReportTlsHandshake(TlsHandshakeEvent handshake)
        {
        }

        public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent)
        {
        }

        public void ReportTlsMessage(TlsMessageEvent message)
        {
        }

        public void ReportRequestHeader(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportResponseHeader(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportDataSent(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportDataReceived(ReadOnlySpan<byte> bytes)
        {
        }
    }
}
