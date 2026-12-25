using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Fitness finding STD-353: on Windows <c>--connect-to "BÜCHER.example:80:..."</c> matched <c>http://bücher.example/</c>
/// although the case differs only in a non-ASCII letter. Curl 8.23.0 (Windows) compares host names
/// case-insensitively for ASCII only, so that entry does not match and the transfer exits 6.
/// </summary>
[TestClass]
public sealed class FitnessStd353Tests
{
    private const string PunycodeHost = "xn--bcher-kva.example";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void Map_OnWindowsWithEntryDifferingInNonAsciiCase_LeavesTheConnectionAlone()
    {
        var destination = new ConnectToMappings(["BÜCHER.example:80:127.0.0.1:9"]).Map(PunycodeHost, 80);

        Diagnostics.Assert("mapped", false, destination.IsMapped);
        Assert.IsFalse(destination.IsMapped);
        Assert.AreEqual(PunycodeHost, destination.Host);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void Map_OnWindowsWithLowerCaseUnicodeEntry_StillMatches()
    {
        var destination = new ConnectToMappings(["bücher.example:80:127.0.0.1:9"]).Map("bücher.example", 80);

        Assert.IsTrue(destination.IsMapped);
        Assert.AreEqual("127.0.0.1", destination.Host);
    }

    [TestMethod]
    public void HostMatchesOn_OnWindowsWithEntryDifferingInNonAsciiCase_DoesNotMatch()
    {
        Assert.IsFalse(ConnectToMappings.HostMatchesOn("BÜCHER.example", PunycodeHost, windowsIdnKeepsNonAsciiCase: true));
        Assert.IsFalse(ConnectToMappings.HostMatchesOn("BÜCHER.example", "bücher.example", windowsIdnKeepsNonAsciiCase: true));
        Assert.IsFalse(ConnectToMappings.HostMatchesOn("bücher.example", "BÜCHER.example", windowsIdnKeepsNonAsciiCase: true));
    }

    [TestMethod]
    public void HostMatchesOn_OnWindowsWithTheTextAsTyped_MatchesInAsciiCase()
    {
        Utf8Locale.RequireToConvertUnicodeHostNames();

        Assert.IsTrue(ConnectToMappings.HostMatchesOn("BÜCHER.EXAMPLE", "BÜCHER.example", windowsIdnKeepsNonAsciiCase: true));
        Assert.IsTrue(ConnectToMappings.HostMatchesOn("bücher.example", "bücher.example", windowsIdnKeepsNonAsciiCase: true));
        Assert.IsTrue(ConnectToMappings.HostMatchesOn("XN--BCHER-KVA.example", "bücher.example", windowsIdnKeepsNonAsciiCase: true));
        Assert.IsTrue(ConnectToMappings.HostMatchesOn(string.Empty, "anything", windowsIdnKeepsNonAsciiCase: true));
    }

    [TestMethod]
    public void HostMatchesOn_OffWindows_FoldsNonAsciiCaseThroughIdna()
    {
        Assert.IsTrue(ConnectToMappings.HostMatchesOn("BÜCHER.example", "bücher.example", windowsIdnKeepsNonAsciiCase: false));
    }
}
