namespace Curl.Output;

/// <summary>Pins <c>WriteOutJson.QuoteBytes</c> to curl 8.24.0's <c>jsonescape</c> (test1671).</summary>
[TestClass]
public sealed class WriteOutJsonQuoteBytesTests
{
    [TestMethod]
    public void QuoteBytes_LatinOneByteThatIsNotUtf8_IsEscapedAsU00Xx()
    {
        Assert.AreEqual("\"abc\\u00e9\"", WriteOutJson.QuoteBytes("abc\u00E9"));
    }

    [TestMethod]
    public void QuoteBytes_ValidUtf8Sequences_StayAsReceived()
    {
        Assert.AreEqual("\"abc\u00C3\u00A9\"", WriteOutJson.QuoteBytes("abc\u00C3\u00A9"));
        Assert.AreEqual("\"\u00E2\u0082\u00AC\"", WriteOutJson.QuoteBytes("\u00E2\u0082\u00AC"));
        Assert.AreEqual("\"\u00F0\u009F\u0098\u0080\"", WriteOutJson.QuoteBytes("\u00F0\u009F\u0098\u0080"));
    }

    [TestMethod]
    public void QuoteBytes_CutSequence_IsEscapedAsU00Xx()
    {
        Assert.AreEqual("\"abc\\u00c3\"", WriteOutJson.QuoteBytes("abc\u00C3"));
    }

    [TestMethod]
    public void QuoteBytes_BadSecondOrContinuationByte_EscapesTheLeadByte()
    {
        Assert.AreEqual("\"\\u00e0\\u0080\\u0080\"", WriteOutJson.QuoteBytes("\u00E0\u0080\u0080"));
        Assert.AreEqual("\"\\u00ed\\u00a0\\u0080\"", WriteOutJson.QuoteBytes("\u00ED\u00A0\u0080"));
        Assert.AreEqual("\"\\u00f0\\u0080\\u0080\\u0080\"", WriteOutJson.QuoteBytes("\u00F0\u0080\u0080\u0080"));
        Assert.AreEqual("\"\\u00f4\\u0090\\u0080\\u0080\"", WriteOutJson.QuoteBytes("\u00F4\u0090\u0080\u0080"));
        Assert.AreEqual("\"\\u00e2\\u0082A\"", WriteOutJson.QuoteBytes("\u00E2\u0082A"));
        Assert.AreEqual("\"\\u00c0\\u00af\\u00ff\\u0080\"", WriteOutJson.QuoteBytes("\u00C0\u00AF\u00FF\u0080"));
    }

    [TestMethod]
    public void QuoteBytes_AsciiAndControlCharacters_AreEscapedAsQuoteDoes()
    {
        Assert.AreEqual("\"a\\\"\\n\\u0001\"", WriteOutJson.QuoteBytes("a\"\n\u0001"));
        Assert.AreEqual("\"\u0100\"", WriteOutJson.QuoteBytes("\u0100"));
    }
}
