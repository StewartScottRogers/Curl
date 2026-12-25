using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// STD-498 of the outside fitness review (BL-6909): a DoH server that accepts but never answers ends the
/// resolve at <c>--connect-timeout</c> with curl 8.24.0's <c>Connection timeout after N ms</c> and its closing
/// <c>Failed to connect ... Timeout was reached</c> line, and at <c>-m</c> with <c>Resolving timed out after N
/// milliseconds</c> (measured with curlimages/curl 8.24.0 against an <c>openssl s_server -www</c> DoH server on 2026-12-19).
/// </summary>
[TestClass]
public sealed class Std498DohConnectTimeoutTests
{
    private const string DohUrl = "https://127.0.0.1:21800/dns-query";

    [TestMethod]
    public async Task ConnectAsync_DohServerNeverAnswersAtTheConnectTimeout_FailsWithConnectionTimeoutAndTheClosingLine()
    {
        var events = new RecordingTransferEvents();

        var result = await ConnectAsync(isConnectLimitMaxTime: false, events);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Connection timeout after 3000 ms", result.ErrorMessage);
        Assert.AreEqual(
            "Connection timeout after 3000 ms|Failed to connect to slow.example:80 after 3000 ms: Timeout was reached",
            string.Join("|", events.Info));
    }

    [TestMethod]
    public async Task ConnectAsync_DohServerNeverAnswersAtMaxTime_FailsWithResolvingTimedOutAndNoClosingLine()
    {
        var events = new RecordingTransferEvents();

        var result = await ConnectAsync(isConnectLimitMaxTime: true, events);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Resolving timed out after 3000 milliseconds", result.ErrorMessage);
        Assert.DoesNotContain(line => line.StartsWith("Failed to connect", StringComparison.Ordinal), events.Info);
    }

    private static async Task<ConnectResult> ConnectAsync(bool isConnectLimitMaxTime, RecordingTransferEvents events)
    {
        var clock = new ManualTimeProvider();
        var dohResolver = new DohDnsResolver(new StallingConnector(() => clock.Advance(3000)), new Uri(DohUrl));
        var connector = new TcpConnector(dohResolver, new FakeTcpDialer(), new FakeTlsProvider(), clock, connectTimeout: TimeSpan.FromSeconds(3))
        {
            IsConnectLimitMaxTime = isConnectLimitMaxTime,
        };

        return await connector.ConnectAsync(new ConnectTarget("slow.example", 80, UseTls: false) { Events = events }, CancellationToken.None);
    }

    /// <summary>A connector whose connect never ends until its token is cancelled, as a DoH server that accepts and never answers.</summary>
    private sealed class StallingConnector(Action onStalled) : IConnector
    {
        public async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            onStalled();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("An infinite delay ended without being cancelled.");
        }
    }
}
