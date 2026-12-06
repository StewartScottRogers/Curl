using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that the UDP-based extended protocols reach a SOCKS5 proxy given with <c>-x</c> through its UDP relay (RFC 1928
/// section 7, BL-6469, ADR-1546) and send no datagram straight to the server: against a loopback stand-in proxy a
/// <c>coap://</c> GET and a UDP <c>dns://</c> query complete with exit 0, <c>socks5h://</c> names the target by host
/// name (address type 3) without resolving it, and a SOCKS4 proxy, which has no UDP, is still refused with exit 97.
/// </summary>
[TestClass]
public sealed class CurlSocks5UdpAssociateIntegrationTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [TestCategory("Integration")]
    public async Task RunAsync_CoapGetThroughASocks5Proxy_WritesThePayloadWithExit0AndSendsNothingToTheServer()
    {
        using var target = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var port = ((IPEndPoint)target.Client.LocalEndPoint!).Port;
        await using var proxy = new Socks5UdpAssociateStandInProxy(CoapContentAnswer);

        var (exitCode, output, error) = await RunAsync(["-sS", "-m", "20", "-x", $"socks5://127.0.0.1:{proxy.Port}", $"coap://127.0.0.1:{port}/hello"]);

        Diagnostics.Act("exit code, output, stderr", $"{exitCode}, {output}, {error}");
        Assert.AreEqual(0, exitCode, error);
        Assert.AreEqual("hello", output);
        CollectionAssert.AreEqual(new byte[] { 3 }, proxy.Commands);
        CollectionAssert.AreEqual(new[] { "1 127.0.0.1" }, proxy.DatagramDestinations);
        Assert.AreEqual(0, target.Available);
    }

    [TestMethod]
    [TestCategory("Integration")]
    public async Task RunAsync_UdpDnsQueryThroughASocks5Proxy_WritesTheAnswerWithExit0AndSendsNothingToTheServer()
    {
        using var target = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var port = ((IPEndPoint)target.Client.LocalEndPoint!).Port;
        await using var proxy = new Socks5UdpAssociateStandInProxy(DnsAddressAnswer);

        var (exitCode, output, error) = await RunAsync(["-sS", "-m", "20", "-x", $"socks5://127.0.0.1:{proxy.Port}", $"dns://127.0.0.1:{port}/example.com"]);

        Diagnostics.Act("exit code, output, stderr", $"{exitCode}, {output}, {error}");
        Assert.AreEqual(0, exitCode, error);
        StringAssert.Contains(output, "192.0.2.1");
        CollectionAssert.AreEqual(new byte[] { 3 }, proxy.Commands);
        Assert.AreEqual(0, target.Available);
    }

    [TestMethod]
    [TestCategory("Integration")]
    public async Task RunAsync_CoapGetThroughASocks5hProxy_NamesTheTargetByHostNameAndResolvesNothing()
    {
        await using var proxy = new Socks5UdpAssociateStandInProxy(CoapContentAnswer);

        var (exitCode, output, error) = await RunAsync(["-sS", "-m", "20", "-x", $"socks5h://127.0.0.1:{proxy.Port}", "coap://coap-target.invalid:5683/hello"]);

        Diagnostics.Act("exit code, output, stderr", $"{exitCode}, {output}, {error}");
        Assert.AreEqual(0, exitCode, error);
        Assert.AreEqual("hello", output);
        CollectionAssert.AreEqual(new[] { "3 coap-target.invalid" }, proxy.DatagramDestinations);
    }

    [TestMethod]
    [TestCategory("Integration")]
    [DataRow("coap://127.0.0.1:{0}/hello", null)]
    [DataRow("coaps://127.0.0.1:{0}/hello", null)]
    [DataRow("dns://127.0.0.1:{0}/example.com", "quic")]
    [DataRow("webtransport://127.0.0.1:{0}/echo", null)]
    public async Task RunAsync_ThroughASocks4Proxy_IsRefusedWithExit97AndSendsNoDatagram(string url, string? dnsTransport)
    {
        using var target = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var port = ((IPEndPoint)target.Client.LocalEndPoint!).Port;
        await using var proxy = new Socks5UdpAssociateStandInProxy(_ => null);
        string[] transport = dnsTransport is null ? [] : ["--dns-transport", dnsTransport];

        var (exitCode, _, error) = await RunAsync(["-sS", "-m", "20", "-x", $"socks4://127.0.0.1:{proxy.Port}", .. transport, string.Format(CultureInfo.InvariantCulture, url, port)]);

        Diagnostics.Act("exit code, stderr", $"{exitCode}, {error}");
        Assert.AreEqual(97, exitCode, error);
        StringAssert.Contains(error, "SOCKS5 proxy's UDP ASSOCIATE");
        Assert.IsEmpty(proxy.Commands);
        Assert.AreEqual(0, target.Available);
    }

    private static async Task<(int ExitCode, string Output, string Error)> RunAsync(string[] arguments)
    {
        using MemoryStream standardOutput = new();
        using MemoryStream standardError = new();
        using MemoryStream standardInput = new();
        int exitCode = await CurlComposition
            .CreateRunner(standardOutput, standardError, standardInput, standardOutputIsTerminal: false)
            .RunAsync(arguments);
        return (exitCode, Encoding.UTF8.GetString(standardOutput.ToArray()), Encoding.UTF8.GetString(standardError.ToArray()));
    }

    // A piggybacked 2.05 Content acknowledgement carrying "hello" (RFC 7252 sections 3 and 5.2.1).
    private static byte[]? CoapContentAnswer(byte[] request)
    {
        var tokenLength = request[0] & 0x0F;
        return [(byte)(0x60 | tokenLength), 0x45, request[2], request[3], .. request.AsSpan(4, tokenLength), 0xFF, .. "hello"u8];
    }

    // The query's question with one A record, 192.0.2.1, answering it (RFC 1035 section 4.1).
    private static byte[]? DnsAddressAnswer(byte[] query)
    {
        var end = 12;
        while (query[end] != 0)
        {
            end += query[end] + 1;
        }

        end += 5;
        return
        [
            query[0], query[1], 0x81, 0x80, 0, 1, 0, 1, 0, 0, 0, 0,
            .. query.AsSpan(12, end - 12),
            0xC0, 0x0C, 0, 1, 0, 1, 0, 0, 1, 0x2C, 0, 4, 192, 0, 2, 1,
        ];
    }
}
