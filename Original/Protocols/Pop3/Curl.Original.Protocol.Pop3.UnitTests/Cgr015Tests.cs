using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// Pins CGR-015 part 5 (BL-3842, ADR-0907): a POP3 <c>-X</c> custom request holding a non-ASCII character is sent as UTF-8 on every platform (ADR-1542, superseding ADR-0907; Windows' Unicode curl 8.23.0 measured on 2026-12-05). The ANSI cases below pass an injected encoding. Real curl 8.22.0 on Windows (code page 1252) was
/// measured with <c>Record-CurlExchange.ps1</c> on 2026-10-26; the encoding is passed in, so
/// every case runs the same on Linux and macOS.
/// </summary>
[TestClass]
public sealed class Cgr015Tests
{
    private static Encoding Windows1252 { get; } = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

    private static Pop3CommandLineText Ansi { get; } = new(Windows1252);

    private static Pop3CommandLineText Utf8 { get; } = Pop3CommandLineText.Platform;

    // curl 8.23.0 on Windows (Unicode) sends the UTF-8 bytes: dict:// d:日本 sent \e6\97\a5, -u é日 sent c3 a9 e6 97 a5 (BL-6416).
    [TestMethod]
    public void Platform_EveryPlatform_SendsUtf8Bytes()
    {
        byte[] actual = Pop3CommandLineText.Platform.GetBytes("é日");

        CollectionAssert.AreEqual(new byte[] { 0xC3, 0xA9, 0xE6, 0x97, 0xA5 }, actual);
    }

    [TestMethod]
    [DataRow("XFOO é", "XFOO é", DisplayName = "é is E9")]
    [DataRow("XFOO €", "XFOO \u0080", DisplayName = "€ is 80")]
    public void Choose_CustomCommandInWindows1252_SendsItsCodePageBytes(string custom, string expected)
    {
        // curl -s -S -u u:p -X "XFOO é" pop3://127.0.0.1:P/ sent XFOO E9 CRLF, and with € XFOO 80.
        Pop3Command? command = Pop3Command.Choose(Context(custom), Ansi);

        Assert.AreEqual(expected, command?.Line);
    }

    [TestMethod]
    public void Choose_CustomCommandInUtf8_SendsItsUtf8Bytes()
    {
        Pop3Command? command = Pop3Command.Choose(Context("XFOO é"), Utf8);

        Assert.AreEqual("XFOO Ã©", command?.Line);
    }

    private static TransferContext Context(string custom) =>
        new() { Url = CurlUrl.Parse("pop3://127.0.0.1/"), Output = Stream.Null, Mail = new MailRequestOptions { CustomCommand = custom } };
}
