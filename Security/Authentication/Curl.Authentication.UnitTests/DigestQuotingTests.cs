namespace Curl.Authentication;

[TestClass]
public sealed class DigestQuotingTests
{
    [TestMethod]
    public void Quote_BytesFromEightyHexUp_AreSentAsTheyAre()
    {
        Assert.AreEqual("Ã©Ã\u0081ÿ", DigestQuoting.Quote("Ã©Ã\u0081ÿ"));
    }

    [TestMethod]
    public void Quote_ControlCodesAndDelete_ArePercentEncodedInUppercaseHex()
    {
        Assert.AreEqual("%0A%0D%00%1F%7F", DigestQuoting.Quote("\n\r\0\u001f\u007f"));
    }

    [TestMethod]
    public void Quote_QuoteAndBackslash_GetABackslashBefore()
    {
        Assert.AreEqual("a\\\"b\\\\c~", DigestQuoting.Quote("a\"b\\c~"));
    }
}
