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

    private static void AssertStartedOver(HttpNegotiateConnectionState state)
    {
        Assert.AreEqual(HttpNegotiateStage.None, state.Stage);
        Assert.IsFalse(state.HasNegotiateData);
        Assert.IsFalse(state.HasMultipleRequests);
        Assert.IsFalse(state.NoAuthPersist);
        Assert.IsFalse(state.HasPersistentAuthHeader);
    }
}
