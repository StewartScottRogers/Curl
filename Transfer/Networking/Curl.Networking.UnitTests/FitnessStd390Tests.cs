using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Fitness finding STD-390: <c>--connect-to "bücher.example::..."</c> stopped matching <c>http://bücher.example/</c>
/// after STD-379, because the connection's host arrives in punycode and the entry was then compared as written.
/// </summary>
[TestClass]
public sealed class FitnessStd390Tests
{
    private const string UnicodeHost = "bücher.example";

    private const string PunycodeHost = "xn--bcher-kva.example";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void Map_WithUnicodeEntryAndUnicodeUrlTypedHost_SendsTheConnectionToTheDestination()
    {
        Diagnostics.Arrange("entry", UnicodeHost + "::127.0.0.1:9");

        var destination = new ConnectToMappings([UnicodeHost + "::127.0.0.1:9"]).Map(PunycodeHost, 80, UnicodeHost);

        Diagnostics.Assert("mapped", true, destination.IsMapped);
        Assert.IsTrue(destination.IsMapped);
        Assert.AreEqual("127.0.0.1", destination.Host);
    }

    [TestMethod]
    public void Map_WithUnicodeEntryAndPunycodeUrlWithNoTypedHost_LeavesTheConnectionAlone()
    {
        var destination = new ConnectToMappings([UnicodeHost + "::127.0.0.1:9"]).Map(PunycodeHost, 80, typedHost: null);

        Diagnostics.Assert("mapped", false, destination.IsMapped);
        Assert.IsFalse(destination.IsMapped);
    }

    [TestMethod]
    public void Map_WithPunycodeEntryAndUnicodeUrlTypedHost_SendsTheConnectionToTheDestination()
    {
        Utf8Locale.RequireToConvertUnicodeHostNames();

        var destination = new ConnectToMappings([PunycodeHost + "::127.0.0.1:9"]).Map(PunycodeHost, 80, UnicodeHost);

        Diagnostics.Assert("mapped", true, destination.IsMapped);
        Assert.IsTrue(destination.IsMapped);
        Assert.AreEqual("127.0.0.1", destination.Host);
        Assert.AreEqual(9, destination.Port);
    }

    [TestMethod]
    public void ConnectionPoolKeyOf_WithUnicodeEntryAndUnicodeUrl_NamesTheMappedAuthority()
    {
        var target = new ConnectTarget(PunycodeHost, 80, UseTls: false) { TlsDisplayHost = UnicodeHost, PoolScheme = "http" };

        var key = ConnectionPoolKey.Of(target, connectTo: new ConnectToMappings([UnicodeHost + "::127.0.0.1:9"]));

        Assert.AreEqual("127.0.0.1:9".ToUpperInvariant(), key!.ConnectToAuthority);
    }
}
