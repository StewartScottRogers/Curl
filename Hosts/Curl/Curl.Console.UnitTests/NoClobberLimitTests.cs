namespace Curl.Console;

/// <summary>Pins <see cref="NoClobberLimit" />: the debug build's <c>CURL_MAX_CLOBBER</c> caps the numbers <c>--no-clobber</c> tries (BL-6203).</summary>
[TestClass]
public sealed class NoClobberLimitTests
{
    [TestMethod]
    [DataRow(true, "100", 99)]
    [DataRow(true, "1", 1)]
    [DataRow(true, "2", 1)]
    [DataRow(true, "100000", 99999)]
    [DataRow(true, "100001", 9998)]
    [DataRow(true, "0", 9998)]
    [DataRow(true, "20000", 19999)]
    [DataRow(true, "-5", 9998)]
    [DataRow(true, "many", 9998)]
    [DataRow(true, null, 9998)]
    [DataRow(false, "100", 9998)]
    public void Of_VariableAndSwitch_GivesTheCapOrTheDefault(bool honours, string? value, int expected)
    {
        int actual = NoClobberLimit.Of(honours, name => name == "CURL_MAX_CLOBBER" ? value : null);

        Assert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void Of_NoReader_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => NoClobberLimit.Of(true, null!));
}
