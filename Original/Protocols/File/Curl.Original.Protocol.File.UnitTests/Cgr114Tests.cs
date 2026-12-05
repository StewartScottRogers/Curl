using System.Text;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.File;

/// <summary>
/// Pins CGR-114 (BL-3643, ADR-0864, superseded in part by ADR-1542, BL-6416): the bytes of a <c>file://</c> path's
/// <c>%XX</c> escapes are read as UTF-8 on every platform, as Windows' own Unicode curl 8.23.0 reads them
/// (measured 2026-12-05: <c>%E6%97%A5%E6%9C%AC.txt</c> opens <c>日本.txt</c> and <c>%C3%A9.txt</c> opens
/// <c>é.txt</c>, while <c>%E9.txt</c>, a byte that is not UTF-8, exits 37), and curl 8.18.0 on Linux passes the
/// bytes to <c>open()</c> unchanged, so <c>caf%E9.txt</c> opens the file named by the raw bytes <c>caf\xE9.txt</c>.
/// </summary>
[TestClass]
public sealed class Cgr114Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    // ~/curlnet/curl -sS file://$PWD/caf%E9.txt opens the raw-byte name caf\xE9.txt, exit 0; Windows' curl exits 37.
    [TestMethod]
    public void TryParse_ALoneLatin1Escape_KeepsTheRawByteForOpen()
    {
        FileUrlPath path = Parsed("file:///d/caf%E9.txt");

        Diagnostics.Assert("os path", Native("/d/caf\uDCE9.txt"), path.OsPath);
        Assert.AreEqual(Native("/d/caf\uDCE9.txt"), path.OsPath);
        CollectionAssert.AreEqual(
            Encoding.ASCII.GetBytes(Native("/d/caf")).Concat([(byte)0xE9]).Concat(Encoding.ASCII.GetBytes(".txt")).ToArray(),
            RawBytePath.ToBytes(path.OsPath));
    }

    // curl 8.23.0 on Windows: file:///<dir>/%E6%97%A5%E6%9C%AC.txt opens 日本.txt (BL-6416).
    [TestMethod]
    [DataRow("file:///d/%E6%97%A5%E6%9C%AC.txt", "/d/日本.txt")]
    [DataRow("file:///d/caf%C3%A9.txt", "/d/café.txt")]
    public void TryParse_Utf8Escapes_ReadAsTheCharacters(string url, string expected)
    {
        FileUrlPath path = Parsed(url);

        Diagnostics.Assert("os path", Native(expected), path.OsPath);
        Assert.AreEqual(Native(expected), path.OsPath);
    }

    [TestMethod]
    public void TryParse_PublicOnEveryPlatform_ReadsUtf8EscapesAsTheCharacters()
    {
        Assert.IsTrue(FileUrlPath.TryParse(CurlUrl.Parse("file:///d/%E6%97%A5.txt"), out var path));

        Assert.AreEqual(Native("/d/日.txt"), path.OsPath);
    }

    [TestMethod]
    public void TryParse_PublicAndAByteThatIsNotUtf8_KeepsTheRawByteOnEveryPlatform()
    {
        Assert.IsTrue(FileUrlPath.TryParse(CurlUrl.Parse("file:///d/caf%E9.txt"), out var path));

        Assert.AreEqual(Native("/d/caf\uDCE9.txt"), path.OsPath);
    }

    private static FileUrlPath Parsed(string url)
    {
        Assert.IsTrue(FileUrlPath.TryParse(CurlUrl.Parse(url), false, bytes => RawBytePath.FromBytes(bytes), out var path), url);
        return path;
    }

    private static string Native(string slashedPath) =>
        slashedPath.Replace('/', Path.DirectorySeparatorChar);
}
