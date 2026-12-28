using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http.UnitTests;

[TestClass]
public sealed class HttpRangeNonUtf8ByteTests
{
    [TestMethod]
    public void Format_ARangeHoldingANonUtf8Byte_SendsTheByte_Std631()
    {
        byte[] head = HttpRequestHeadFormatter.Format(CurlUrl.Parse("http://h/"), new Curl.Protocol.Abstractions.HttpRequestOptions(), range: "bytes=a\uDCE9b");

        CollectionAssert.AreEqual("Range: bytes=a"u8.ToArray().Append((byte)0xE9).Append((byte)'b').ToArray(), RangeLineOf(head));
    }

    private static byte[] RangeLineOf(byte[] head)
    {
        int start = head.AsSpan().IndexOf("Range: "u8);
        return head.AsSpan(start, head.AsSpan(start).IndexOf("\r\n"u8)).ToArray();
    }
}
