using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Pins that a <see cref="PooledConnection" /> keeps the Negotiate state of its underlying connection,
/// so a later lease of the connection sees what an earlier transfer left, as curl keeps
/// <c>http_negotiate_state</c> on the connection, and a new connection starts afresh (BL-6730).
/// </summary>
[TestClass]
public sealed class PooledConnectionNegotiateStateTests
{
    private readonly FakeConnector _inner = new();
    private readonly ManualTimeProvider _time = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task NegotiateState_OfAReusedConnection_IsTheStateTheEarlierLeaseLeft()
    {
        await using PoolingConnector pool = new(_inner, _time);
        ConnectResult first = await pool.ConnectAsync(Target(), CancellationToken.None);
        HttpNegotiateConnectionState left = first.Connection!.NegotiateState!;
        left.Stage = HttpNegotiateStage.Succeeded;
        first.Connection.MarkReusable();
        await first.Connection.DisposeAsync();

        ConnectResult reused = await pool.ConnectAsync(Target(), CancellationToken.None);

        Diagnostics.Arrange("earlier lease", "left the Negotiate stage Succeeded");
        Diagnostics.Assert("reused", true, reused.IsReused);
        Diagnostics.Assert("stage seen", HttpNegotiateStage.Succeeded, reused.Connection!.NegotiateState!.Stage);
        Assert.IsTrue(reused.IsReused);
        Assert.AreSame(left, reused.Connection.NegotiateState);
        await reused.Connection.DisposeAsync();
    }

    [TestMethod]
    public async Task NegotiateState_OfANewConnection_StartsAtNone()
    {
        await using PoolingConnector pool = new(_inner, _time);
        ConnectResult first = await pool.ConnectAsync(Target(), CancellationToken.None);
        first.Connection!.NegotiateState!.Stage = HttpNegotiateStage.Succeeded;

        ConnectResult second = await pool.ConnectAsync(Target(), CancellationToken.None);

        Diagnostics.Arrange("first connection", "still in use, its Negotiate stage Succeeded");
        Diagnostics.Assert("second is new", false, second.IsReused);
        Diagnostics.Assert("second's stage", HttpNegotiateStage.None, second.Connection!.NegotiateState!.Stage);
        Assert.IsFalse(second.IsReused);
        Assert.AreEqual(HttpNegotiateStage.None, second.Connection.NegotiateState.Stage);
        await first.Connection.DisposeAsync();
        await second.Connection.DisposeAsync();
    }

    private static ConnectTarget Target() => new("origin.example", 80, false) { PoolScheme = "http" };
}
