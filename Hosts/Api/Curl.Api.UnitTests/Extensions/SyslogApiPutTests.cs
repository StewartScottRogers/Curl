using System.Net;
using System.Text;
using Curl.Api.Composition;
using Curl.Extension.Composition;
using Curl.Protocol.Abstractions;

namespace Curl.Api.Extensions;

/// <summary>
/// A <c>PUT</c> to <c>syslog://</c> is <c>curl -T</c>'s upload, one message for each line, and a <c>POST</c> is <c>-d</c>'s
/// one message (ADR-2033). The real engine and syslog handler run over a fake datagram connector, so nothing is sent.
/// </summary>
[TestClass]
public sealed class SyslogApiPutTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task SendAsync_PutThreeLines_SendsThreeMessages()
    {
        RecordingSyslogCollector collector = await SendAsync(HttpMethod.Put);

        Assert.AreEqual(3, collector.Messages.Count);
        StringAssert.EndsWith(collector.Messages[0], "one");
        StringAssert.EndsWith(collector.Messages[1], "two");
        StringAssert.EndsWith(collector.Messages[2], "three");
    }

    [TestMethod]
    public async Task SendAsync_PostThreeLines_SendsOneMessage()
    {
        RecordingSyslogCollector collector = await SendAsync(HttpMethod.Post);

        StringAssert.Contains(collector.Messages.Single(), "two");
    }

    private async Task<RecordingSyslogCollector> SendAsync(HttpMethod method)
    {
        RecordingSyslogCollector collector = new();
        await using CurlClient client = CurlClient.Create(
            new CurlClientOptions(),
            _ => null,
            services => ExtendedProtocolHandlers.Create(services with { DatagramConnector = collector }),
            new ExtensionHookActivation([], [], [], []));

        CurlResponse response = await client.SendAsync(
            new CurlRequest(method, "syslog://collector.invalid") { Body = CurlContent.FromBytes("one\ntwo\nthree\n"u8.ToArray()) },
            TestContext.CancellationToken);
        await response.Body.CopyToAsync(Stream.Null, TestContext.CancellationToken);
        await response.Body.DisposeAsync();
        return collector;
    }

    /// <summary>A datagram connector whose one channel records each datagram as text.</summary>
    private sealed class RecordingSyslogCollector : IDatagramConnector, IDatagramChannel
    {
        public List<string> Messages { get; } = [];

        public EndPoint ServerEndPoint { get; } = new IPEndPoint(IPAddress.Loopback, 514);

        public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken) =>
            ValueTask.FromResult(DatagramOpenResult.Opened(this));

        public ValueTask SendAsync(ReadOnlyMemory<byte> datagram, EndPoint destination, CancellationToken cancellationToken)
        {
            Messages.Add(Encoding.UTF8.GetString(datagram.Span).TrimEnd('\n'));
            return ValueTask.CompletedTask;
        }

        public ValueTask<DatagramReceived> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
