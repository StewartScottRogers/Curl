namespace Curl.Protocol.Abstractions.UnitTests;

/// <summary>
/// GF-0156 (upstream test 2952): curl 8.24.0 checks the host IDNA converted as it checks a host name,
/// so a name whose mapping yields a character a host name cannot hold is refused with exit 3.
/// </summary>
[TestClass]
public sealed class Gf0156ConvertedHostCheckTests
{
    [TestMethod]
    [DataRow("prefix＠suffix")]
    [DataRow("prefix%EF%BC%A0suffix")]
    [DataRow("a℀b")]
    [DataRow("ü。。")]
    public void TryNormalizeReadingHost_MappedHostNotAllowedInName_IsRefusedAsIdnConversionFailed(string host)
    {
        bool accepted = CurlUrlHost.TryNormalizeReadingHost(host, refuseUnconvertibleName: true, hostAsWindows1252: false, out _, out _, out _, out CurlUrlRejection rejection);

        Assert.IsFalse(accepted);
        Assert.AreEqual(CurlUrlRejection.IdnConversionFailed, rejection);
    }

    [TestMethod]
    [DataRow("prefix@suffix", false)]
    [DataRow("aa/cb.test", false)]
    [DataRow("xn--tda..", false)]
    [DataRow("xn--tda.", true)]
    [DataRow("xn--bcher-kva.example", true)]
    public void IsAllowedAfterIdnConversion_ConvertedHost_IsAllowedUnlessCharacterOrDotsRefused(string converted, bool expected) =>
        Assert.AreEqual(expected, CurlUrlHost.IsAllowedAfterIdnConversion(converted));

    [TestMethod]
    public void TryNormalizeReadingHost_MappedHostNotAllowedInNameForUrlApi_KeepsTheNameAsWritten()
    {
        bool accepted = CurlUrlHost.TryNormalizeReadingHost("prefix＠suffix", refuseUnconvertibleName: false, hostAsWindows1252: false, out _, out string idnHost, out _, out _);

        Assert.IsTrue(accepted);
        Assert.AreEqual("prefix＠suffix", idnHost);
    }

    [TestMethod]
    public void TryNormalizeReadingHost_MappedHostStillAllowed_IsConverted()
    {
        bool accepted = CurlUrlHost.TryNormalizeReadingHost("Ｂücher.example", refuseUnconvertibleName: true, hostAsWindows1252: false, out _, out string idnHost, out _, out _);

        Assert.IsTrue(accepted);
        Assert.AreEqual("xn--bcher-kva.example", idnHost);
    }
}
