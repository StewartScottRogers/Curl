using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Kafka.Client;

/// <summary>Checks that <c>--ssl-reqd</c> never lets a cleartext scheme send anything (ADR-1704, EXT-264).</summary>
[TestClass]
public sealed class KafkaSslRequiredTests
{
    [TestMethod]
    [DataRow("kafka://h/topic", "Requested SSL level failed: kafka:// cannot give the TLS --ssl-reqd requires; use kafkas://")]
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

        TransferResult result = await RunAsync(connector, "kafka://h/topic", TransportSecurityLevel.Try);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(1, connector.Connects);
    }

    [TestMethod]
    public async Task ExecuteAsync_SslReqdOnTheTlsScheme_GoesOnToConnect()
    {
        CountingFailingConnector connector = new();

        TransferResult result = await RunAsync(connector, "kafkas://h/topic", TransportSecurityLevel.Required);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(1, connector.Connects);
    }

    private static async Task<TransferResult> RunAsync(IConnector connector, string url, TransportSecurityLevel sslLevel) =>
        await new KafkaProtocolHandler(connector).ExecuteAsync(new TransferContext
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
}
