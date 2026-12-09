using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins STD-381: a <c>-J</c> <c>Content-Disposition</c> name holding the raw byte E9 (not valid UTF-8).
/// curl 8.23.0 on Windows fails with exit 23 and creates no file; on Linux it creates the raw-byte name.
/// </summary>
[TestClass]
public sealed class FitnessStd381Tests
{
    private const string Head = "HTTP/1.1 200 OK\r\nContent-Disposition: attachment; filename=\"café-17.txt\"\r\n\r\n";

    private readonly InMemoryFileSystem files = new();

    private static byte[] HeadWithRawByte()
    {
        byte[] latin1 = Encoding.Latin1.GetBytes(Head);
        return latin1;
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task WriteAsync_NonUtf8NameOnWindows_FailsTheOpenAndCreatesNoFile()
    {
        DeferredOutputFileStream output = new(files, "u.txt", FileWriteMode.Truncate);
        RemoteHeaderNameStream stream = new(output, null, name => name);

        await Assert.ThrowsExactlyAsync<IOException>(async () => await stream.WriteAsync(HeadWithRawByte()));

        Assert.IsFalse(output.IsOpen);
        Assert.IsNull(output.OpenFailureWarning);
        Assert.AreEqual(Encoding.Latin1.GetByteCount("Content-Disposition: attachment; filename=\"café-17.txt\"\r\n"), output.FailedWriteLength);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public async Task WriteAsync_NonUtf8NameOffWindows_OpensTheNamedFile()
    {
        DeferredOutputFileStream output = new(files, "u.txt", FileWriteMode.Truncate);
        RemoteHeaderNameStream stream = new(output, null, name => name);

        await stream.WriteAsync(HeadWithRawByte());

        Assert.IsTrue(output.IsOpen);
        Assert.AreEqual("caf\uDCE9-17.txt", output.Path);
    }
}
