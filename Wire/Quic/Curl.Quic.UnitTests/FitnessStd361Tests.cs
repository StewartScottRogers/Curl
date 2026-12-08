using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Quic;

/// <summary>
/// Fitness finding STD-361 (BL-6516), case (b): a server that answers every QUIC Initial with
/// Version Negotiation listing only versions the client does not speak. curl 8.23.0's ngtcp2
/// fails <c>ngtcp2_conn_read_pkt</c> with <c>ERR_RECV_VERSION_NEGOTIATION</c> and reports exit 56
/// with its closing "Failed to connect to" line, where Curl ended with exit 7 and its own sentence.
/// </summary>
[TestClass]
public sealed class FitnessStd361Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task RunHandshakeAsync_VersionNegotiationListingOnlyAnUnknownVersion_FailsWithExit56ThatEndsWithFailedToConnect()
    {
        Diagnostics.Arrange("server", "answers every Initial with Version Negotiation listing only 0x1a2a3a4a");
        using QuicTestServer server = new() { VersionNegotiation = [0x1a2a3a4a] };
        QuicTestChannel channel = new(server);
        using QuicClientConnectionState handshake = QuicClientConnectionStateTest.Client();

        QuicHandshakeFailure? failure;
        using (Diagnostics.Phase("handshake"))
        {
            failure = await new QuicClientConnector(new ManualTimerTimeProvider()).RunHandshakeAsync(handshake, channel, null, TestContext.CancellationToken);
        }

        Diagnostics.Act("failure", FormattableString.Invariant($"{failure?.ExitCode}: {failure?.Message}"));
        Diagnostics.Assert("exit code", CurlExitCode.RecvError, failure!.ExitCode);
        Assert.AreEqual(CurlExitCode.RecvError, failure.ExitCode);
        Diagnostics.Assert("message lists the offered version", true, failure.Message.Contains("0x1a2a3a4a", StringComparison.Ordinal));
        StringAssert.Contains(failure.Message, "0x1a2a3a4a");
        Diagnostics.Assert("ends with Failed to connect", true, failure.EndsWithFailedToConnect);
        Assert.IsTrue(failure.EndsWithFailedToConnect);
    }
}
