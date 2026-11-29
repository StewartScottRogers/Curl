using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

// Which DoH look-ups with no address say the server answered so, and which TcpConnector then keeps as a
// negative DNS entry, as curl 8.22.0 was measured to (ADR-1512, BL-6160).
public sealed partial class DohDnsResolverTests
{
    private const byte FormatError = 1;
    private const byte ServerFailure = 2;
    private const byte NameError = 3;

    [TestMethod]
    [DataRow(NameError, NameError, DnsLookupFailure.DohNoAddress)]
    [DataRow((byte)0, (byte)0, DnsLookupFailure.DohNoAddress)]
    [DataRow(NameError, (byte)0, DnsLookupFailure.DohNoAddress)]
    [DataRow(NameError, ServerFailure, DnsLookupFailure.None)]
    [DataRow(ServerFailure, NameError, DnsLookupFailure.None)]
    [DataRow((byte)0, ServerFailure, DnsLookupFailure.None)]
    [DataRow(FormatError, FormatError, DnsLookupFailure.None)]
    public async Task ResolveWithFailureReasonAsync_WithNoAddress_SaysWhetherEveryAnswerGaveNone(
        byte codeOfA, byte codeOfAaaa, DnsLookupFailure expected)
    {
        var resolver = new DohDnsResolver(Answering(Ok(NoAddress(DnsRecordType.A, codeOfA)), Ok(NoAddress(DnsRecordType.Aaaa, codeOfAaaa))), MeasuredDohUrl);
        Diagnostics.Arrange("A, AAAA response codes", $"{codeOfA}, {codeOfAaaa}");

        var resolution = await resolver.ResolveWithFailureReasonAsync("example.test", CancellationToken.None);

        Diagnostics.Assert("failure", expected, resolution.Failure);
        Assert.IsEmpty(resolution.Addresses);
        Assert.AreEqual(expected, resolution.Failure);
    }

    [TestMethod]
    [DataRow("HTTP/1.1 503 Service Unavailable\r\nConnection: close\r\nContent-Length: 0\r\n\r\n")]
    [DataRow("HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Length: 4\r\n\r\njunk")]
    [DataRow("")]
    public async Task ResolveWithFailureReasonAsync_WithNoDecodedAnswer_DoesNotSayTheServerAnsweredNone(string response)
    {
        var resolver = new DohDnsResolver(Answering(Response(response), Response(response)), MeasuredDohUrl);
        Diagnostics.Arrange("response", response);

        var resolution = await resolver.ResolveWithFailureReasonAsync("example.test", CancellationToken.None);

        Diagnostics.Assert("failure", DnsLookupFailure.None, resolution.Failure);
        Assert.IsEmpty(resolution.Addresses);
        Assert.AreEqual(DnsLookupFailure.None, resolution.Failure);
    }

    [TestMethod]
    public async Task ConnectAsync_AfterADohAnswerWithNoAddress_ReportsANegativeDnsEntryAndSendsNoQuery()
    {
        // curl 8.22.0 --doh-url, every query answered NXDOMAIN: one A and one AAAA query in the whole run.
        var doh = Answering(Ok(NoAddress(DnsRecordType.A, NameError)), Ok(NoAddress(DnsRecordType.Aaaa, NameError)));
        var connector = ConnectorOver(new DohDnsResolver(doh, MeasuredDohUrl));
        var target = new ConnectTarget("example.test", 80, UseTls: false);
        var second = new RecordingTransferEvents();
        await connector.ConnectAsync(target, CancellationToken.None);

        var result = await connector.ConnectAsync(target with { Events = second }, CancellationToken.None);

        Diagnostics.Assert("queries", 2, doh.Opened.Count);
        Assert.HasCount(2, doh.Opened);
        Assert.AreEqual(CurlExitCode.CouldntResolveHost, result.ExitCode);
        CollectionAssert.AreEqual(
            new[] { "Negative DNS entry", "Could not resolve host: example.test", "Could not resolve: example.test:80", "Could not resolve: example.test" },
            second.Info.ToArray());
    }

    [TestMethod]
    public async Task ConnectAsync_ToAnHttpsOriginAfterADohAnswerWithNoAddress_ReportsTheCachedHttpsRecordAndNegativeEntry()
    {
        var doh = Answering(
            Ok(NoAddress(DnsRecordType.Https, NameError)), Ok(NoAddress(DnsRecordType.A, NameError)), Ok(NoAddress(DnsRecordType.Aaaa, NameError)));
        var connector = ConnectorOver(new DohDnsResolver(doh, MeasuredDohUrl));
        var target = new ConnectTarget("example.test", 443, UseTls: true) { PoolScheme = "https" };
        var second = new RecordingTransferEvents();
        await connector.ConnectAsync(target, CancellationToken.None);

        var result = await connector.ConnectAsync(target with { Events = second }, CancellationToken.None);

        Diagnostics.Assert("queries", 3, doh.Opened.Count);
        Assert.HasCount(3, doh.Opened);
        Assert.AreEqual(CurlExitCode.CouldntResolveHost, result.ExitCode);
        CollectionAssert.AreEqual(
            new[]
            {
                "Hostname example.test was found in DNS cache", "HTTPS-RR example.test:443: -", "Negative DNS entry",
                "Could not resolve host: example.test", "Could not resolve: example.test:443", "Could not resolve: example.test",
            },
            second.Info.ToArray());
    }

    [TestMethod]
    public async Task ConnectAsync_AfterDohRequestsGotNoAnswer_LooksTheNameUpAgain()
    {
        // curl 8.22.0 --doh-url https://127.0.0.1:1/dns: nothing is kept, so every transfer looks the name up.
        var doh = Answering(Response(""), Response(""), Response(""), Response(""));
        var connector = ConnectorOver(new DohDnsResolver(doh, MeasuredDohUrl));
        var target = new ConnectTarget("example.test", 80, UseTls: false);
        var second = new RecordingTransferEvents();
        await connector.ConnectAsync(target, CancellationToken.None);

        await connector.ConnectAsync(target with { Events = second }, CancellationToken.None);

        Diagnostics.Assert("queries", 4, doh.Opened.Count);
        Assert.HasCount(4, doh.Opened);
        Assert.DoesNotContain("Negative DNS entry", second.Info);
    }

    private static TcpConnector ConnectorOver(DohDnsResolver resolver) =>
        new(resolver, new FakeTcpDialer(), new FakeTlsProvider(), new ManualTimeProvider()) { AsksHttpsRecords = true };

    // The reply to the type's query with no answer record, carrying the response code.
    private static byte[] NoAddress(DnsRecordType recordType, byte responseCode)
    {
        var reply = AnswerTo(recordType);
        reply[3] = (byte)((reply[3] & 0xF0) | responseCode);
        return reply;
    }
}
