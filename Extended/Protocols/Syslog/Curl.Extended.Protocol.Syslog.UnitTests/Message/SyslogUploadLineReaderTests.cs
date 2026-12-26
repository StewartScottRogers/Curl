using System.Text;
using Curl.Extended.Protocol.Syslog.Message;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.UnitTests.Message;

[TestClass]
public sealed class SyslogUploadLineReaderTests
{
    private static async Task<List<string>> ReadAllAsync(Stream upload)
    {
        SyslogUploadLineReader reader = new(upload);
        List<string> lines = [];
        while (await reader.ReadLineAsync(CancellationToken.None) is { } line)
        {
            lines.Add(Encoding.UTF8.GetString(line));
        }

        return lines;
    }

    [TestMethod]
    [DataRow("a\nb\n", "a|b")]
    [DataRow("a\r\nb\r\n", "a|b")]
    [DataRow("\n\r\na\n\nb", "a|b")]
    [DataRow("a\r", "a\r")]
    [DataRow("a\rb\r\r\n", "a\rb\r")]
    [DataRow("", "")]
    [DataRow("\n\r\n", "")]
    public async Task ReadLineAsync_Upload_GivesItsLinesWithoutEndings(string upload, string expected)
    {
        List<string> lines = await ReadAllAsync(new MemoryStream(Encoding.UTF8.GetBytes(upload)));

        CollectionAssert.AreEqual(expected.Split('|', StringSplitOptions.RemoveEmptyEntries), lines);
    }

    [TestMethod]
    public async Task ReadLineAsync_UploadReadOneByteAtATime_GivesTheSameLines()
    {
        List<string> lines = await ReadAllAsync(new OneByteStream("one\r\ntwo"u8.ToArray()));

        CollectionAssert.AreEqual(new[] { "one", "two" }, lines);
    }

    [TestMethod]
    public async Task ReadLineAsync_FirstLine_DoesNotReadTheWholeUpload()
    {
        MemoryStream upload = new(Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("line\n", 100_000))));

        await new SyslogUploadLineReader(upload).ReadLineAsync(CancellationToken.None);

        Assert.IsLessThan(upload.Length, upload.Position);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("\n")]
    [DataRow("\r\n")]
    public async Task ReadLineAsync_LineOfTheMaximumLength_GivesIt(string ending)
    {
        string line = new('a', SyslogUploadLineReader.MaximumLineLength);

        List<string> lines = await ReadAllAsync(new MemoryStream(Encoding.UTF8.GetBytes(line + ending)));

        Assert.HasCount(1, lines);
        Assert.AreEqual(line, lines[0]);
    }

    [TestMethod]
    [DataRow(1, "")]
    [DataRow(1, "\n")]
    [DataRow(100_000, "")]
    public async Task ReadLineAsync_LongerLine_EndsWithExit55(int excess, string ending)
    {
        byte[] upload = Encoding.UTF8.GetBytes(new string('a', SyslogUploadLineReader.MaximumLineLength + excess) + ending);

        SyslogException failure = await Assert.ThrowsExactlyAsync<SyslogException>(() => ReadAllAsync(new MemoryStream(upload)));

        Assert.AreEqual(CurlExitCode.SendError, failure.ExitCode);
    }

    private sealed class OneByteStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..1], cancellationToken);
    }
}
