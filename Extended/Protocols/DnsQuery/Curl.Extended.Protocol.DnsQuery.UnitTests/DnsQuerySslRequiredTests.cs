using Curl.Extended.Protocol.DnsQuery.Client;
using Curl.Extended.Protocol.DnsQuery.UnitTests.Transport;
using Curl.Extended.Protocol.DnsQuery.UnitTests.Transport.Tls;
using Curl.Extended.Protocol.DnsQuery.UnitTests.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.DnsQuery.UnitTests;

/// <summary>BL-7105: under <c>--ssl-reqd</c> a <c>dns://</c> query is never sent in clear text (ADR-1752).</summary>
[TestClass]
public sealed class DnsQuerySslRequiredTests
{
    [TestMethod]
    [DataRow("udp")]
    [DataRow("tcp")]
    public async Task ExecuteAsync_SslRequiredOverACleartextTransport_FailsWithExit64AndSendsNothing(string transport)
    {
        var server = new ScriptedDnsServer((_, _) => [], []);

        TransferResult result = await QueryAsync(server, transport, TransportSecurityLevel.Required);

        Assert.AreEqual(
            (CurlExitCode.UseSslFailed, $"Requested SSL level failed: dns:// over {transport} cannot give the TLS --ssl-reqd requires; use --dns-transport tls, quic or https"),
            (result.ExitCode, result.ErrorMessage));
        Assert.IsEmpty(server.Opened);
        Assert.IsEmpty(server.Datagrams);
    }

    [TestMethod]
    public async Task ExecuteAsync_SslRequiredOverTls_SendsTheQuery()
    {
        byte[] answer = DnsWire.SingleAnswer(1, [192, 0, 2, 1]);
        answer[0] = 0x12;
        answer[1] = 0x34;
        var server = new ScriptedDnsServer((_, _) => [], [.. DnsWire.UInt16(answer.Length), .. answer]);

        TransferResult result = await QueryAsync(server, "tls", TransportSecurityLevel.Required);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.HasCount(1, server.Opened);
    }

    private static ValueTask<TransferResult> QueryAsync(ScriptedDnsServer server, string transport, TransportSecurityLevel level)
    {
        var handler = new DnsQueryProtocolHandler(new(server, server, new HandshakingTlsProvider(), null!), () => [], _ => [0x12, 0x34]);
        var context = new TransferContext { Url = CurlUrl.Parse("dns://h/example.com"), Output = new MemoryStream(), SslLevel = level };
        return handler.ExecuteAsync(new DnsQueryContext(context, transport, json: false));
    }
}
