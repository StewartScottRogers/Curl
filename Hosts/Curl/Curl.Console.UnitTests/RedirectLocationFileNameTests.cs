using System.Text;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins the file name <see cref="RedirectLocationFileName" /> reads from a <c>Location</c> line,
/// the name curl 8.21.0 gives a <c>-J -L</c> file without <c>Content-Disposition</c> (BL-1809).
/// </summary>
[TestClass]
public sealed class RedirectLocationFileNameTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("Location: /16420002\r\n", "16420002")]
    [DataRow("LOCATION:  dir/a%20b.txt?q=/x#f/y\r\n", "a%20b.txt")]
    [DataRow("location: http://host:8080/d/e.bin#frag", "e.bin")]
    [DataRow("Location: http://host\r\n", "host")]
    [DataRow("Location: http://host:8080?x=/y\r\n", "host:8080")]
    [DataRow("Location: /dir/\r\n", "")]
    [DataRow("Location: ?q=1\r\n", "")]
    [DataRow("Location:\r\n", "")]
    [DataRow("Location: e.txt", "e.txt")]
    public void Find_LocationLine_GivesTheLastPathSegment(string line, string expected)
    {
        Diagnostics.Arrange("line", line.ReplaceLineEndings("\\n"));

        string? found = RedirectLocationFileName.Find(Encoding.ASCII.GetBytes(line), Encoding.UTF8);

        Diagnostics.Assert("file name", expected, found ?? "(none)");
        Assert.AreEqual(expected, found);
    }

    [TestMethod]
    [DataRow("Content-Location: /x.txt\r\n")]
    [DataRow("Loc\r\n")]
    public void Find_NotALocationLine_GivesNone(string line)
    {
        Diagnostics.Arrange("line", line.ReplaceLineEndings("\\n"));

        string? found = RedirectLocationFileName.Find(Encoding.ASCII.GetBytes(line), Encoding.UTF8);

        Diagnostics.Assert("file name", "(none)", found ?? "(none)");
        Assert.IsNull(found);
    }

    [TestMethod]
    [DataRow(new byte[] { 0xC3, 0xA9, 0x74, 0xC3, 0xA9 }, new int[] { 0xE9, 0x74, 0xE9 })]
    [DataRow(new byte[] { 0xE6, 0x97, 0xA5, 0xE6, 0x9C, 0xAC }, new int[] { 0x65E5, 0x672C })]
    [DataRow(new byte[] { 0x61, 0x80, 0x9F }, new int[] { 0x61, 0xDC80, 0xDC9F })]
    [DataRow(new byte[] { 0x63, 0x61, 0x66, 0xE9 }, new int[] { 0x63, 0x61, 0x66, 0xDCE9 })]
    [DataRow(new byte[] { 0x61, 0xC2, 0xA0 }, new int[] { 0x61, 0xA0 })]
    public void Find_NonAsciiName_KeepsItsBytes(byte[] name, int[] codeUnits)
    {
        string expected = string.Concat(codeUnits.Select(unit => (char)unit));
        byte[] line = [.. "Location: /"u8, .. name, .. "\r\n"u8];
        Diagnostics.Arrange("name bytes", Convert.ToHexString(name));

        string? found = RedirectLocationFileName.Find(line, ContentDispositionFileName.FileNameEncoding);

        Diagnostics.Assert("file name", expected, found ?? "(none)");
        Assert.AreEqual(expected, found);
        CollectionAssert.AreEqual(name, ContentDispositionFileName.FileNameEncoding.GetBytes(found!));
    }
}
