namespace Curl.Protocol.Abstractions.UnitTests;

/// <summary>
/// STD-560 (BL-7046): a label that is not ASCII and has <c>--</c> at its third and fourth characters is refused,
/// <c>xn--</c> included, as curl 8.24.0 refuses <c>http://xn--ü.example/</c> with exit 3.
/// </summary>
[TestClass]
public sealed class CurlUrlHostNonAsciiXnLabelTests
{
    [TestMethod]
    [DataRow("xn--ü.example")]
    [DataRow("XN--ü.example")]
    [DataRow("a.xn--ü")]
    [DataRow("ab--ü.example")]
    public void TryNormalize_NonAsciiLabelWithHyphensAtThirdAndFourth_IsAnIdnConversionFailure(string host)
    {
        bool accepted = CurlUrlHost.TryNormalizeReadingHost(host, refuseUnconvertibleName: true, hostAsWindows1252: false, out _, out _, out _, out CurlUrlRejection rejection);

        Assert.IsFalse(accepted);
        Assert.AreEqual(CurlUrlRejection.IdnConversionFailed, rejection);
    }
}
