using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// STD-553 (BL-7043): <c>curl -T /dev/null</c> on Linux and macOS uploads a body of unknown size, because <c>stat</c>
/// finds no regular file, though the device seeks.
/// </summary>
[TestClass]
public sealed class UploadDeviceFileTests
{
    [TestMethod]
    [DataRow("/dev/null", false, false)]
    [DataRow("/dir/empty", false, true)]
    [DataRow("/dev/null", true, true)]
    public async Task RunAsync_UploadFile_HasASizeUnlessItIsADeviceOffWindows(string path, bool runsOnWindows, bool sized)
    {
        using MemoryStream standardOutput = new();
        using MemoryStream standardError = new();
        InMemoryFileSystem fileSystem = new();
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
            .RunAsync(["-sS", "-T", path, "http://127.0.0.1/a"]);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(sized, http.Contexts[0].Upload is not StandardInputUploadStream);
    }
}
