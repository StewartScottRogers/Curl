using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins STD-609 (BL-7498): the name <c>-J</c> takes from a <c>Location</c> or <c>Content-Disposition</c> whose bytes
/// are not valid UTF-8. On Windows the whole name is read in the ANSI code page, as curl 8.24.0's official build
/// reads it, so the file's name holds no lone surrogate; elsewhere the file gets the raw bytes. A valid UTF-8 name
/// is read as UTF-8 on every platform (ADR-1542).
/// </summary>
[TestClass]
public sealed class FitnessStd609CodePageTests
{
    private const string Location = "HTTP/1.1 302 Found\r\nLocation: /t/";

    private const string Disposition = "HTTP/1.1 200 OK\r\nContent-Disposition: attachment; filename=";

    private static readonly Encoding Windows1252 = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(Location, "61809F", "a\u20AC\u0178")]
    [DataRow(Location, "62E9", "b\u00E9")]
    [DataRow(Location, "63818D", "c\u0081\u008D")]
    [DataRow(Location, "6DC3A9E9", "m\u00C3\u00A9\u00E9")]
    [DataRow(Location, "62C3A9", "b\u00E9")]
    [DataRow(Location, "F09F9280", "\U0001F480")]
    [DataRow(Disposition, "67E980", "g\u00E9\u20AC")]
    [DataRow(Disposition, "F09F9280", "\U0001F480")]
    public async Task WriteAsync_WithAnAnsiCodePage_GivesANameWithoutLoneSurrogates(string head, string nameBytes, string expected) =>
        Assert.AreEqual(expected + ".txt", await NameOfAsync(head, nameBytes, Windows1252));

    [TestMethod]
    [DataRow(Location, "61809F")]
    [DataRow(Disposition, "62E9")]
    public async Task WriteAsync_WithoutAnAnsiCodePage_KeepsTheRawBytes(string head, string nameBytes)
    {
        string name = await NameOfAsync(head, nameBytes, ansiCodePage: null);

        Assert.AreEqual(nameBytes + "2E747874", Convert.ToHexString(ContentDispositionFileName.FileNameEncoding.GetBytes(name)));
    }

    [TestMethod]
    public async Task WriteAsync_LocationNamingNoFileWithAnAnsiCodePage_KeepsTheName()
    {
        DeferredOutputFileStream output = new(new InMemoryFileSystem(), "u.txt", FileWriteMode.Truncate);
        RemoteHeaderNameStream stream = new(output, null, name => name, Windows1252);

        await stream.WriteAsync(Encoding.ASCII.GetBytes(Location + "\r\nServer: x\r\n\r\n"), TestContext.CancellationToken);

        Assert.AreEqual("u.txt", output.Path);
    }

    [TestMethod]
    public void OrUtf8_NoCodePage_IsUtf8() => Assert.AreEqual(Encoding.UTF8, WindowsAnsiCodePage.OrUtf8(null));

    [TestMethod]
    public void OrUtf8_ACodePage_IsThatCodePage() => Assert.AreSame(Windows1252, WindowsAnsiCodePage.OrUtf8(Windows1252));

    [TestMethod]
    public void Active_ReadsAnyByteWithoutALoneSurrogate() =>
        Assert.IsFalse(WindowsAnsiCodePage.Active.GetString([0x61, 0x80, 0x9F, 0xE9]).Any(char.IsSurrogate));

    private async Task<string> NameOfAsync(string head, string nameBytes, Encoding? ansiCodePage)
    {
        DeferredOutputFileStream output = new(new InMemoryFileSystem(), "u.txt", FileWriteMode.Truncate);
        RemoteHeaderNameStream stream = new(output, null, name => name, ansiCodePage);

        await stream.WriteAsync((byte[])[.. Encoding.ASCII.GetBytes(head), .. Convert.FromHexString(nameBytes), .. ".txt\r\n\r\n"u8], TestContext.CancellationToken);

        return output.Path;
    }
}
