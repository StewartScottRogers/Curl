using Curl.Testing;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// Pins <see cref="HttpNegotiateConnectionState" />: a new one starts at
/// <see cref="HttpNegotiateStage.None" /> with no flag set, and <see cref="HttpNegotiateConnectionState.Reset" />
/// brings any state back there, as curl's <c>http_auth_nego_reset</c> does (BL-6730).
/// </summary>
[TestClass]
public sealed class HttpNegotiateConnectionStateTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void New_StartsAtNoneWithNoFlagSet()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);

        HttpNegotiateConnectionState state = new();

        diagnostics.Assert("stage", HttpNegotiateStage.None, state.Stage);
        AssertStartedOver(state);
    }

    [TestMethod]
    public void Reset_AfterEveryFlagAndAStageWereSet_StartsTheConnectionOver()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        HttpNegotiateConnectionState state = new()
        {
            Stage = HttpNegotiateStage.Succeeded,
            HasNegotiateData = true,
            HasMultipleRequests = true,
            NoAuthPersist = true,
            HasPersistentAuthHeader = true,
        };
        diagnostics.Arrange("state", "Succeeded, every flag set");

        state.Reset();

        diagnostics.Assert("stage", HttpNegotiateStage.None, state.Stage);
        AssertStartedOver(state);
    }

    [TestMethod]
    public void FailAfterTokenSent_AfterATokenWasSent_WritesCurlsLineClosesTheConnectionAndStartsOver()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        HttpNegotiateConnectionState state = new() { Stage = HttpNegotiateStage.Done, HasMultipleRequests = true };
        RecordingInfoEvents events = new();
        diagnostics.Arrange("state", "Done, more than one request");

        state.FailAfterTokenSent(events);

        diagnostics.Assert("info lines", HttpNegotiateConnectionState.FailedAfterTokenLine, string.Join(" | ", events.Info));
        CollectionAssert.AreEqual(new[] { "Negotiate failed after a token was sent, closing connection" }, events.Info);
        Assert.IsTrue(state.ClosesConnection);
        AssertStartedOver(state);
    }

    [TestMethod]
    public void Reset_AfterTheConnectionWasMarkedToClose_KeepsItClosing()
    {
        HttpNegotiateConnectionState state = new() { ClosesConnection = true };

        state.Reset();

        Assert.IsTrue(state.ClosesConnection);
    }

    [TestMethod]
    public void FailAfterTokenSent_WithoutEvents_Throws()
    {
        HttpNegotiateConnectionState state = new();

        Assert.ThrowsExactly<ArgumentNullException>(() => state.FailAfterTokenSent(null!));
    }

    private static void AssertStartedOver(HttpNegotiateConnectionState state)
    {
        Assert.AreEqual(HttpNegotiateStage.None, state.Stage);
        Assert.IsFalse(state.HasNegotiateData);
        Assert.IsFalse(state.HasMultipleRequests);
        Assert.IsFalse(state.NoAuthPersist);
        Assert.IsFalse(state.HasPersistentAuthHeader);
    }

    private sealed class RecordingInfoEvents : ITransferEvents
    {
        public List<string> Info { get; } = [];

        public void ReportInfo(string text) => Info.Add(text);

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
