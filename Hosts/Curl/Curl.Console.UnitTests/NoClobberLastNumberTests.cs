namespace Curl.Console;

/// <summary>Pins the last number <c>--no-clobber</c> tries: curl 8.23.0's <c>next_num &lt; MAX_CLOBBER_ATTEMPTS (9999)</c> loop stops at 9998 (STD-292, BL-6398).</summary>
[TestClass]
public sealed class NoClobberLastNumberTests
{
    [TestMethod]
    public void LastNumber_IsOneBelowCurlsMaxClobberAttempts()
    {
        Assert.AreEqual(9998, NoClobberFileName.LastNumber);
    }

    [TestMethod]
    public void Of_NoVariable_GivesTheLastNumber()
    {
        Assert.AreEqual(9998, NoClobberLimit.Of(false, _ => null));
    }
}
