using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Fitness finding STD-379: a Unicode <c>--connect-to</c> entry matched a URL typed in punycode; curl compares the
/// entry as written, so it does not (exit 6).
/// </summary>
[TestClass]
public sealed class FitnessStd379Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void Map_WithUnicodeEntryAndPunycodeUrlHost_DoesNotMatch()
    {
        Diagnostics.Arrange("entry", "bücher.example::127.0.0.1:9");

        var destination = new ConnectToMappings(["bücher.example::127.0.0.1:9"]).Map("xn--bcher-kva.example", 80);

        Diagnostics.Assert("mapped", false, destination.IsMapped);
        Assert.IsFalse(destination.IsMapped);
        Assert.AreEqual("xn--bcher-kva.example", destination.Host);
    }

    [TestMethod]
    public void Map_WithUnicodeEntryAndUnicodeUrlHost_Matches()
    {
        Diagnostics.Arrange("entry", "bücher.example::127.0.0.1:9");

        var destination = new ConnectToMappings(["bücher.example::127.0.0.1:9"]).Map("bücher.example", 80);

        Diagnostics.Assert("mapped", true, destination.IsMapped);
        Assert.IsTrue(destination.IsMapped);
        Assert.AreEqual("127.0.0.1", destination.Host);
    }
}
