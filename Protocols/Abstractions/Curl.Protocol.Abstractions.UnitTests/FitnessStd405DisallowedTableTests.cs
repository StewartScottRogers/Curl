namespace Curl.Protocol.Abstractions.UnitTests;

/// <summary>
/// BL-6678: WinIDN (<c>IdnToAscii</c>) refuses every code point UTS #46 (Unicode 15.1) marks disallowed, not only the
/// characters a category test finds; each row below was measured with System32 curl.exe 8.23.0 (exit 3).
/// </summary>
[TestClass]
public sealed class FitnessStd405DisallowedTableTests
{
    [TestMethod]
    [DataRow("\u04C0")]
    [DataRow("\u0897")]
    [DataRow("\u10A0")]
    [DataRow("\u115F")]
    [DataRow("\u17B4")]
    [DataRow("\u1806")]
    [DataRow("\u1B4E")]
    [DataRow("\u2132")]
    [DataRow("\u2183")]
    [DataRow("\u3164")]
    [DataRow("\uA7CB")]
    [DataRow("\uFE30")]
    [DataRow("\uFFA0")]
    [DataRow("\uFFFC")]
    [DataRow("\U000105C0")]
    [DataRow("\U00010D40")]
    public void Map_DisallowedCodePointOutsideTheCategoryTest_Transitional_IsReplacedByTheReplacementCharacter(string character) =>
        Assert.IsTrue(CurlUrlHostNameMapping.Map("a" + character + "b.example", transitional: true).Contains('\uFFFD'));

    [TestMethod]
    public void Map_DisallowedCodePointOutsideTheCategoryTest_NonTransitional_IsKept() =>
        Assert.AreEqual("a\u2132b.example", CurlUrlHostNameMapping.Map("a\u2132b.example", transitional: false));

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    [DataRow("a\u2132b.example")]
    [DataRow("a\u10A0b.example")]
    [DataRow("a\u3164b.example")]
    public void TryNormalizeReadingHost_OnWindows_RefusesTheDisallowedCodePoint(string host)
    {
        Assert.IsFalse(CurlUrlHost.TryNormalizeReadingHost(host, refuseUnconvertibleName: true, hostAsWindows1252: false, out _, out _, out _, out CurlUrlRejection rejection));
        Assert.AreEqual(CurlUrlRejection.IdnConversionFailed, rejection);
    }

    [TestMethod]
    [DataRow(0x80, true)]
    [DataRow(0x9F, true)]
    [DataRow(0x7F, false)]
    [DataRow(0xA0, false)]
    [DataRow(0xE9, false)]
    [DataRow(0x2132, true)]
    [DataRow(0x2131, false)]
    [DataRow(0x2133, false)]
    [DataRow(0x10FFFF, true)]
    public void Contains_CodePoint_SaysWhetherUts46DisallowsIt(int codePoint, bool expected) =>
        Assert.AreEqual(expected, CurlUrlHostNameDisallowedRanges.Contains(codePoint));
}
