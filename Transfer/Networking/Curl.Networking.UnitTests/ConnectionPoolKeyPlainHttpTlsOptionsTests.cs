using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Pins that a <see cref="PoolingConnector" /> whose configuration is an <see cref="IPoolingConfiguration" />
/// keys a connection on the part the configuration says matters to the target, so TLS options of a later
/// <c>--next</c> group do not stop it reusing a cleartext connection, and that a configuration may bar
/// every pooled connection for a target while the connection it opens is still pooled (BL-6236).
/// </summary>
[TestClass]
public sealed class ConnectionPoolKeyPlainHttpTlsOptionsTests
{
    private readonly ManualTimeProvider _time = new();

    [TestMethod]
    public void Of_ConfigurationsThatCompareEqualForTheTarget_GiveEqualKeys()
    {
        var target = Target();
        var first = ConnectionPoolKey.Of(target, new FakeConfiguration("verifies", "plain"));
        var second = ConnectionPoolKey.Of(target, new FakeConfiguration("insecure", "plain"));

        Assert.AreEqual(first, second);
    }

    [TestMethod]
    public void Of_ConfigurationsThatCompareDifferentlyForTheTarget_GiveDifferentKeys()
    {
        var target = Target();
        var first = ConnectionPoolKey.Of(target, new FakeConfiguration("verifies", "plain-a"));
        var second = ConnectionPoolKey.Of(target, new FakeConfiguration("verifies", "plain-b"));

        Assert.AreNotEqual(first, second);
    }

    [TestMethod]
    public void Of_AConfigurationThatIsNotAPoolingConfiguration_IsComparedWhole()
    {
        var target = Target();

        Assert.AreNotEqual(ConnectionPoolKey.Of(target, "verifies"), ConnectionPoolKey.Of(target, "insecure"));
        Assert.AreEqual(ConnectionPoolKey.Of(target, "verifies"), ConnectionPoolKey.Of(target, "verifies"));
    }

    [TestMethod]
    public async Task ConnectAsync_LaterGroupWithOtherTlsOptions_ReusesTheCleartextConnection()
    {
        var cache = new ConnectionCache(_time);
        await ReturnToCacheAsync(new PoolingConnector(new FakeConnector(), cache, new FakeConfiguration("verifies", "plain")));
        var laterInner = new FakeConnector();

        var result = await new PoolingConnector(laterInner, cache, new FakeConfiguration("insecure", "plain"))
            .ConnectAsync(Target(), CancellationToken.None);

        Assert.IsTrue(result.IsReused);
        Assert.IsEmpty(laterInner.Targets);
    }

    [TestMethod]
    public async Task ConnectAsync_ConfigurationRequiringNewConnection_OpensOneAndPoolsIt()
    {
        var cache = new ConnectionCache(_time);
        await ReturnToCacheAsync(new PoolingConnector(new FakeConnector(), cache, new FakeConfiguration("a", "plain")));
        var requiringInner = new FakeConnector();
        var requiring = new PoolingConnector(requiringInner, cache, new FakeConfiguration("a", "plain") { RequiresNew = true });

        var opened = await requiring.ConnectAsync(Target(), CancellationToken.None);
        opened.Connection!.MarkReusable();
        await opened.Connection.DisposeAsync();
        var laterInner = new FakeConnector();
        var later = await new PoolingConnector(laterInner, cache, new FakeConfiguration("a", "plain"))
            .ConnectAsync(Target(), CancellationToken.None);

        Assert.IsFalse(opened.IsReused);
        Assert.HasCount(1, requiringInner.Targets);
        Assert.IsTrue(later.IsReused);
    }

    private static async Task ReturnToCacheAsync(PoolingConnector connector)
    {
        var result = await connector.ConnectAsync(Target(), CancellationToken.None);
        result.Connection!.MarkReusable();
        await result.Connection.DisposeAsync();
    }

    private static ConnectTarget Target() =>
        new("origin.example", 80, false) { PoolScheme = "http" };

    private sealed record FakeConfiguration(string Tls, string Plain) : IPoolingConfiguration
    {
        public bool RequiresNew { get; init; }

        public object? ComparedFor(ConnectTarget target) => Plain;

        public bool RequiresNewConnectionFor(ConnectTarget target) => RequiresNew;
    }
}
