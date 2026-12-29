using System.Text;

namespace Curl.Extension.WebSocketRepl;

/// <summary>EXT-154: piped standard input is UTF-8 bytes, whatever the Windows console code page (ADR-1037, RFC 6455 section 5.6).</summary>
[TestClass]
public sealed class FitnessExt154Tests
{
    [TestMethod]
    public async Task Utf8ReaderOver_Utf8Line_GivesTheLineWithItsCharactersIntact()
    {
        byte[] bytes = [0x68, 0xc3, 0xa9, 0x6c, 0x6c, 0x6f, 0x20, 0xe2, 0x82, 0xac, 0x20, 0xf0, 0x9f, 0x98, 0x80, 0x0a];
        using TextReader reader = WebSocketReplExtension.Utf8ReaderOver(new MemoryStream(bytes));

        string? line = await reader.ReadLineAsync(CancellationToken.None);

        Assert.AreEqual("héllo € \U0001F600", line);
        CollectionAssert.AreEqual(bytes[..^1], Encoding.UTF8.GetBytes(line!));
    }

    // No byte order mark is expected, so one is text to send, and FF FE never switches the reader to UTF-16.
    [TestMethod]
    [DataRow(new byte[] { 0xEF, 0xBB, 0xBF, 0x68, 0x0A }, "\uFEFFh")]
    [DataRow(new byte[] { 0xFF, 0xFE, 0x68, 0x0A }, "\uFFFD\uFFFDh")]
    public async Task Utf8ReaderOver_InputStartingWithAByteOrderMark_ReadsItAsUtf8Text(byte[] bytes, string expected)
    {
        using TextReader reader = WebSocketReplExtension.Utf8ReaderOver(new MemoryStream(bytes));

        string? line = await reader.ReadLineAsync(CancellationToken.None);

        Assert.AreEqual(expected, line, StringComparer.Ordinal);
    }

    [TestMethod]
    public void Utf8ReaderOver_WithoutStream_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => WebSocketReplExtension.Utf8ReaderOver(null!));
}
