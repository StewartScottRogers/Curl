using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Mqtt5;

/// <summary>Checks that <c>--ssl-reqd</c> never lets a cleartext scheme send anything (ADR-1704, EXT-264).</summary>
[TestClass]
public sealed class Mqtt5SslRequiredTests
{
    [TestMethod]
    [DataRow("mqtt5://h/t", "Requested SSL level failed: mqtt5:// cannot give the TLS --ssl-reqd requires; use mqtt5s://")]
    [DataRow("mqtt5+ws://h/t", "Requested SSL level failed: mqtt5+ws:// cannot give the TLS --ssl-reqd requires; use mqtt5s://")]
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

        TransferResult result = await RunAsync(connector, "mqtt5://h/t", TransportSecurityLevel.Try);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(1, connector.Connects);
    }

    [TestMethod]
    public async Task ExecuteAsync_SslReqdOnTheTlsScheme_GoesOnToConnect()
    {
        CountingFailingConnector connector = new();

        TransferResult result = await RunAsync(connector, "mqtt5s://h/t", TransportSecurityLevel.Required);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(1, connector.Connects);
    }

    private static async Task<TransferResult> RunAsync(IConnector connector, string url, TransportSecurityLevel sslLevel) =>
        await new Mqtt5SchemeHandler(connector).ExecuteAsync(new TransferContext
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
