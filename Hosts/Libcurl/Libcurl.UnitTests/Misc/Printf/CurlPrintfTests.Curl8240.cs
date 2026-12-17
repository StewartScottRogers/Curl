namespace Libcurl.UnitTests.Misc.Printf;

// The curl_mprintf checks curl 8.24.0 added to tests/libtest/lib557.c: an integer precision is not
// capped at the work buffer size, and a width that is both '*' and digits is an invalid format.
public sealed partial class CurlPrintfTests
{
    [TestMethod]
    public void MSNPrintf_PrecisionPastWorkBuffer_PrintsEveryZero()
    {
        (int count, string text) = Format(1024, "%.400d", 7);

        Assert.AreEqual(400, count);
        Assert.AreEqual(new string('0', 399) + "7", text);
    }

    [TestMethod]
    public void MSNPrintf_WidthAndPrecisionPastWorkBuffer_PadsAndPrintsEveryZero()
    {
        (int count, string text) = Format(1024, "%410.400x", 0xab);

        Assert.AreEqual(410, count);
        Assert.AreEqual(new string(' ', 10) + new string('0', 398) + "ab", text);
    }

    [TestMethod]
    [DataRow("%*128d")]
    [DataRow("%*2147483647d")]
    public void MSNPrintf_StarWidthFollowedByDigits_IsInvalidAndWritesNothing(string format)
    {
        (int count, string text) = Format(1024, format, 1, 2);

        Assert.AreEqual(0, count);
        Assert.AreEqual(string.Empty, text);
    }
}
