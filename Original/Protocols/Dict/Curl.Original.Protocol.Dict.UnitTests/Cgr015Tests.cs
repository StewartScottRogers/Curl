using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Dict;

/// <summary>
/// Pins CGR-015 part 5 (BL-3842, ADR-0907): a dict word written with a literal non-ASCII character is sent as UTF-8 on every platform (ADR-1542, superseding ADR-0907; Windows' Unicode curl 8.23.0 measured on 2026-12-05). The ANSI cases below pass an injected encoding. Real curl 8.22.0 on Windows (code page 1252) was
/// measured with <c>Record-CurlExchange.ps1</c> on 2026-10-26; the encoding is passed in, so
/// every case runs the same on Linux and macOS.
/// </summary>
[TestClass]
public sealed class Cgr015Tests
{
    private static Encoding Windows1252 { get; } = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

    private static DictCommandLineText Ansi { get; } = new(Windows1252);

    private static DictCommandLineText Utf8 { get; } = DictCommandLineText.Platform;

    // curl 8.23.0 on Windows (Unicode) sends the UTF-8 bytes: dict:// d:日本 sent \e6\97\a5, -u é日 sent c3 a9 e6 97 a5 (BL-6416).
    [TestMethod]
    public void Platform_EveryPlatform_SendsUtf8Bytes()
    {
        byte[] actual = DictCommandLineText.Platform.GetBytes("é日");

        CollectionAssert.AreEqual(new byte[] { 0xC3, 0xA9, 0xE6, 0x97, 0xA5 }, actual);
    }

    [TestMethod]
    public void TryEncode_LiteralNonAsciiWordInWindows1252_SendsItsCodePageByteEscaped()
    {
        // curl -s -S "dict://127.0.0.1:P/d:é" sent DEFINE ! \ E9 CRLF.
        bool encoded = DictRequest.TryEncode("/d:é", Ansi, out byte[] request, out _);

        Assert.IsTrue(encoded);
        CollectionAssert.AreEqual(Request([.. "DEFINE ! \\"u8, 0xE9]), request);
    }

    [TestMethod]
    public void TryEncode_LiteralNonAsciiWordInUtf8_SendsEachUtf8ByteEscaped()
    {
        bool encoded = DictRequest.TryEncode("/d:é", Utf8, out byte[] request, out _);

        Assert.IsTrue(encoded);
        CollectionAssert.AreEqual(Request([.. "DEFINE ! \\"u8, 0xC3, (byte)'\\', 0xA9]), request);
    }

    private static byte[] Request(byte[] command) =>
        [.. "CLIENT libcurl 8.23.0\r\n"u8, .. command, .. "\r\nQUIT\r\n"u8];
}
