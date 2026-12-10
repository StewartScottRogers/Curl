namespace Curl.Protocol.Abstractions.UnitTests;

/// <summary>
/// STD-405: WinIDN (<c>IdnToAscii</c>) refuses disallowed characters, empty labels after mapping and a leading empty
/// label, so curl 8.23.0 on Windows ends with exit 3 where Linux converts the name.
/// </summary>
[TestClass]
public sealed class FitnessStd405Tests
{
    private static string Host(string label) => label + ".example";

    [TestMethod]
    [DataRow("\u2488")]
    [DataRow("a\u2024b")]
    [DataRow("a\u180Eb")]
    [DataRow("x\U000E0001")]
    [DataRow("a\u2025b")]
    [DataRow("a\u2FF0b")]
    [DataRow("a\u31EFb")]
    [DataRow("a\u180Fb")]
    [DataRow("a\u0378b")]
    [DataRow("a\uE000b")]
    [DataRow("a\u200Eb")]
    [DataRow("a\u2028b")]
    [DataRow("a\u1680b")]
    public void Map_DisallowedCharacterTransitional_IsReplacedByTheReplacementCharacter(string label) =>
        Assert.IsTrue(CurlUrlHostNameMapping.Map(Host(label), transitional: true).Contains('\uFFFD'));

    [TestMethod]
    [DataRow("a\u00ADb")]
    [DataRow("a\u200Bb")]
    [DataRow("a\u3000b")]
    [DataRow("a\u00D7b")]
    [DataRow("a\U000E0100b")]
    public void Map_AcceptedCharacterTransitional_IsKept(string label) =>
        Assert.IsFalse(CurlUrlHostNameMapping.Map(Host(label), transitional: true).Contains('\uFFFD'));

    [TestMethod]
    [DataRow("m\u00FCnchen..example")]
    [DataRow(".m\u00FCnchen.example")]
    [DataRow("a\u3002.example")]
    public void Map_EmptyLabelTransitional_IsReplacedByTheReplacementCharacter(string name) =>
        Assert.IsTrue(CurlUrlHostNameMapping.Map(name, transitional: true).Contains('\uFFFD'));

    [TestMethod]
    [DataRow("m\u00FCnchen.example.", "m\u00FCnchen.example.")]
    [DataRow("a\u3002b.example", "a.b.example")]
    [DataRow("", "")]
    public void Map_NoEmptyLabelTransitional_IsKept(string name, string expected) =>
        Assert.AreEqual(expected, CurlUrlHostNameMapping.Map(name, transitional: true));

    [TestMethod]
    [DataRow("m\u00FCnchen..example", "m\u00FCnchen..example")]
    [DataRow(".m\u00FCnchen.example", ".m\u00FCnchen.example")]
    [DataRow("a\u2488.example", "a\u2488.example")]
    public void Map_NonTransitional_KeepsEmptyLabelsAndDisallowedCharacters(string name, string expected) =>
        Assert.AreEqual(expected, CurlUrlHostNameMapping.Map(name, transitional: false));

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    [DataRow("\u2488.example")]
    [DataRow("a\u2024b.example")]
    [DataRow("a\u180Eb.example")]
    [DataRow("x\U000E0001.example")]
    [DataRow("m\u00FCnchen..example")]
    [DataRow(".m\u00FCnchen.example")]
    [DataRow("a\u3002.example")]
    [DataRow("%C3%BC..example")]
    public void TryNormalizeReadingHost_OnWindows_RefusesTheHost(string host)
    {
        Assert.IsFalse(CurlUrlHost.TryNormalizeReadingHost(host, refuseUnconvertibleName: true, hostAsWindows1252: false, out _, out _, out _, out CurlUrlRejection rejection));
        Assert.AreEqual(CurlUrlRejection.IdnConversionFailed, rejection);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    [DataRow("\u2488.example", "xn--tsh.example")]
    [DataRow("a\u2024b.example", "xn--ab-l3t.example")]
    [DataRow("m\u00FCnchen..example", "xn--mnchen-3ya..example")]
    [DataRow(".m\u00FCnchen.example", ".xn--mnchen-3ya.example")]
    [DataRow("a\u3002.example", "a..example")]
    [DataRow("%C3%BC..example", "xn--tda..example")]
    public void TryNormalizeReadingHost_OffWindows_ContactsTheHost(string host, string expected)
    {
        Assert.IsTrue(CurlUrlHost.TryNormalizeReadingHost(host, refuseUnconvertibleName: true, hostAsWindows1252: false, out _, out string idnHost, out _, out _));
        Assert.AreEqual(expected, idnHost);
    }
}
