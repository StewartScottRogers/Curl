using Curl.Original.Protocol.File.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.File;

/// <summary>
/// Pins <c>-B</c> on <c>file://</c> uploads (STD-577, BL-7054): curl 8.24.0 turns each LF into
/// CRLF off Windows and leaves the bytes alone on Windows.
/// </summary>
[TestClass]
public sealed class FileAsciiUploadTests
{
    [TestMethod]
    [DataRow(true, "line1\r\nline2\r\n", DisplayName = "off Windows -B converts")]
    [DataRow(false, "line1\nline2\n", DisplayName = "on Windows -B does not")]
    public async Task ExecuteAsync_UseAsciiUpload_ConvertsAsThePlatformsCurlDoes(bool convertsAsciiUploads, string written)
    {
        var fileSystem = new FakeFileSystem();
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("file:///dir/u.txt"),
            Output = new ChunkRecordingStream(),
            Upload = new MemoryStream("line1\nline2\n"u8.ToArray()),
            UseAscii = true,
        };

        TransferResult result = await new FileProtocolHandler(fileSystem) { ConvertsAsciiUploads = convertsAsciiUploads }.ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(System.Text.Encoding.ASCII.GetBytes(written), fileSystem.WrittenBytes(OperatingSystem.IsWindows() ? @"\dir\u.txt" : "/dir/u.txt"));
    }
}
