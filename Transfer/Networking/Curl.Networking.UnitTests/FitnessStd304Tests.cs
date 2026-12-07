using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Fitness finding STD-304: <c>--connect-to</c> with a Unicode (IDN) host name matched nothing, so the
/// transfer went to the real host. Curl 8.23.0 matches the entry's host and the URL's host as punycode.
/// </summary>
[TestClass]
public sealed class FitnessStd304Tests
{
    private const string UnicodeHost = "bücher.example";

    private const string PunycodeHost = "xn--bcher-kva.example";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void Map_WithUnicodeEntryHostAndPunycodeRequestHost_SendsTheConnectionToTheDestination()
    {
        Diagnostics.Arrange("entry", UnicodeHost + ":443:localhost:20014");
        Diagnostics.Arrange("request host", PunycodeHost);

        var destination = new ConnectToMappings([UnicodeHost + ":443:localhost:20014"]).Map(PunycodeHost, 443);

        Diagnostics.Act("host", destination.Host);
        Diagnostics.Act("port", destination.Port);
        Diagnostics.Assert("mapped", true, destination.IsMapped);
        Assert.IsTrue(destination.IsMapped);
        Assert.AreEqual("localhost", destination.Host);
        Assert.AreEqual(20014, destination.Port);
    }

    [TestMethod]
    public void Map_WithPunycodeEntryHostAndUnicodeRequestHost_SendsTheConnectionToTheDestination()
    {
        Diagnostics.Arrange("entry", PunycodeHost + ":443:localhost:20014");
        Diagnostics.Arrange("request host", UnicodeHost);

        var destination = new ConnectToMappings([PunycodeHost + ":443:localhost:20014"]).Map(UnicodeHost, 443);

        Diagnostics.Act("host", destination.Host);
        Diagnostics.Assert("mapped", true, destination.IsMapped);
        Assert.IsTrue(destination.IsMapped);
        Assert.AreEqual("localhost", destination.Host);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)] // Windows keeps non-ASCII case apart (STD-353).
    public void Map_WithUnicodeEntryHostInOtherCase_MatchesThePunycodeRequestHost()
    {
        Diagnostics.Arrange("entry", "BÜCHER.example:443:localhost:20014");

        var destination = new ConnectToMappings(["BÜCHER.example:443:localhost:20014"]).Map(PunycodeHost, 443);

        Diagnostics.Assert("mapped", true, destination.IsMapped);
        Assert.IsTrue(destination.IsMapped);
    }

    [TestMethod]
    public void Map_WithUnicodeEntryHostForAnotherName_LeavesTheConnectionAlone()
    {
        Diagnostics.Arrange("entry", "käse.example:443:localhost:20014");

        var destination = new ConnectToMappings(["käse.example:443:localhost:20014"]).Map(PunycodeHost, 443);

        Diagnostics.Assert("mapped", false, destination.IsMapped);
        Assert.IsFalse(destination.IsMapped);
        Assert.AreEqual(PunycodeHost, destination.Host);
    }

    [TestMethod]
    public void Map_WithUnicodeEntryHostIdnaCannotConvert_KeepsItAsWrittenAndDoesNotMatch()
    {
        Diagnostics.Arrange("entry", "-ü.example:443:localhost:20014");

        var destination = new ConnectToMappings(["-ü.example:443:localhost:20014"]).Map(PunycodeHost, 443);

        Diagnostics.Assert("mapped", false, destination.IsMapped);
        Assert.IsFalse(destination.IsMapped);
    }
}
