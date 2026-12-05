using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Gopher;

/// <summary>
/// Pins CGR-015 part 5 (BL-3842, ADR-0907): a gopher selector written with a literal non-ASCII character is sent as UTF-8 on every platform (ADR-1542, superseding ADR-0907; Windows' Unicode curl 8.23.0 measured on 2026-12-05). The ANSI cases below pass an injected encoding. Real curl 8.22.0 on Windows (code page 1252) was
/// measured with <c>Record-CurlExchange.ps1</c> on 2026-10-26; the encoding is passed in, so
/// every case runs the same on Linux and macOS.
/// </summary>
[TestClass]
public sealed class Cgr015Tests
{
    private static Encoding Windows1252 { get; } = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

    private static GopherCommandLineText Ansi { get; } = new(Windows1252);

    private static GopherCommandLineText Utf8 { get; } = GopherCommandLineText.Platform;

    // curl 8.23.0 on Windows (Unicode) sends the UTF-8 bytes: dict:// d:日本 sent \e6\97\a5, -u é日 sent c3 a9 e6 97 a5 (BL-6416).
    [TestMethod]
    public void Platform_EveryPlatform_SendsUtf8Bytes()
    {
        byte[] actual = GopherCommandLineText.Platform.GetBytes("é日");

        CollectionAssert.AreEqual(new byte[] { 0xC3, 0xA9, 0xE6, 0x97, 0xA5 }, actual);
    }

    [TestMethod]
    public void FromUrl_LiteralNonAsciiInWindows1252_SendsItsCodePageByte()
    {
        // curl -s -S "gopher://127.0.0.1:P/0/é" sent 2F E9 0D 0A.
        byte[]? actual = GopherSelector.FromUrl(CurlUrl.Parse("gopher://127.0.0.1:70/0/é"), Ansi);

        CollectionAssert.AreEqual(new byte[] { 0x2F, 0xE9 }, actual);
    }

    [TestMethod]
    public void FromUrl_LiteralNonAsciiInUtf8_SendsItsUtf8Bytes()
    {
        byte[]? actual = GopherSelector.FromUrl(CurlUrl.Parse("gopher://127.0.0.1:70/0/é"), Utf8);

        CollectionAssert.AreEqual(new byte[] { 0x2F, 0xC3, 0xA9 }, actual);
    }

    [TestMethod]
    public void FromUrl_PercentEncodedBytesInWindows1252_SendsTheDecodedBytes()
    {
        byte[]? actual = GopherSelector.FromUrl(CurlUrl.Parse("gopher://127.0.0.1:70/0/%C3%A9"), Ansi);

        CollectionAssert.AreEqual(new byte[] { 0x2F, 0xC3, 0xA9 }, actual);
    }
}
