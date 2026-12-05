using System.Text;
using Curl.Cli;

namespace Curl.Console;

/// <summary>
/// Pins CGR-016's <c>-b</c> part (BL-3545): curl 8.18.0 on Linux sends <c>-b $'a=\xff'</c> as
/// <c>Cookie: a=</c> and the byte FF, so the console encodes a <c>-b</c> string's
/// <see cref="InvalidUtf8ByteEscape" /> surrogate as its byte and every other character as UTF-8,
/// on every platform since Windows' curl is a Unicode build (ADR-1542).
/// </summary>
[TestClass]
public sealed class Cgr016Tests
{
    [TestMethod]
    public void CookieStringEncoding_EscapedByte_GivesTheByte()
    {
        string cookie = "a=" + InvalidUtf8ByteEscape.Decode([0xFF]);

        byte[] bytes = CurlComposition.CookieStringEncoding.GetBytes(cookie);

        CollectionAssert.AreEqual(new byte[] { 0x61, 0x3D, 0xFF }, bytes);
    }

    [TestMethod]
    public void CookieStringEncoding_ValidText_GivesItsUtf8Bytes()
    {
        const string Cookie = "c=中é";

        byte[] bytes = CurlComposition.CookieStringEncoding.GetBytes(Cookie);

        CollectionAssert.AreEqual(Encoding.UTF8.GetBytes(Cookie), bytes);
    }
}
