using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// CGR-015 (BL-3544) as ADR-1542 settles it: Windows' own curl 8.23.0, a Unicode build, echoes the <c>-T</c> name it
/// cannot open in UTF-8, as the Linux build does.
/// </summary>
[TestClass]
public sealed class Cgr015Tests
{
    private const string CannotOpenLine = "curl: cannot open 'ü.txt'";

    [TestMethod]
    public async Task RunAsync_UnopenableUploadFileOnWindows_EchoesItsNameAsUtf8()
    {
        byte[] standardError = await RunUploadOfMissingFileAsync(runsOnWindows: true);

        Assert.IsTrue(Contains(standardError, Encoding.UTF8.GetBytes(CannotOpenLine)), Convert.ToHexString(standardError));
    }

    [TestMethod]
    public async Task RunAsync_UnopenableUploadFileOffWindows_EchoesItsNameAsUtf8()
    {
        byte[] standardError = await RunUploadOfMissingFileAsync(runsOnWindows: false);

        Assert.IsTrue(Contains(standardError, Encoding.UTF8.GetBytes(CannotOpenLine)), Convert.ToHexString(standardError));
    }

    private static async Task<byte[]> RunUploadOfMissingFileAsync(bool runsOnWindows)
    {
        using MemoryStream standardOutput = new();
        using MemoryStream standardError = new();
        InMemoryFileSystem fileSystem = new();
        fileSystem.UnreadablePaths.Add("ü.txt");
        RecordingProtocolHandler http = RecordingProtocolHandler.WritingPath("http");

        int exitCode = await new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([http]), []),
                fileSystem,
                fileSystem,
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows,
                TerminalColumns.Default)
            .RunAsync(["-T", "ü.txt", "http://127.0.0.1/"]);

        Assert.AreEqual((int)CurlExitCode.ReadError, exitCode);
        return standardError.ToArray();
    }

    private static bool Contains(byte[] haystack, byte[] needle) =>
        haystack.AsSpan().IndexOf(needle) >= 0;
}
