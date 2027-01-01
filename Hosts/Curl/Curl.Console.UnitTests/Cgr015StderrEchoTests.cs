using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// CGR-015 part 1b (BL-3893) as ADR-1542 settles it: Windows' own curl 8.23.0, a Unicode build, echoes a refused
/// argument to standard error in UTF-8 (<c>curl --日本</c> prints <c>e6 97 a5 e6 9c ac</c>, measured 2026-12-04), as
/// the Linux build does, and a refused config file line keeps the file's UTF-8 bytes.
/// </summary>
[TestClass]
public sealed class Cgr015StderrEchoTests
{
    private const string UnknownOptionLine = "curl: option --sélent: is unknown";

    [TestMethod]
    public async Task RunAsync_UnknownOptionOnWindows_EchoesItAsUtf8()
    {
        byte[] standardError = await RunUnknownOptionAsync(runsOnWindows: true);

        Assert.IsTrue(Contains(standardError, Encoding.UTF8.GetBytes(UnknownOptionLine)), Convert.ToHexString(standardError));
    }

    [TestMethod]
    public async Task RunAsync_UnknownOptionOffWindows_EchoesItAsUtf8()
    {
        byte[] standardError = await RunUnknownOptionAsync(runsOnWindows: false);

        Assert.IsTrue(Contains(standardError, Encoding.UTF8.GetBytes(UnknownOptionLine)), Convert.ToHexString(standardError));
    }

    [TestMethod]
    public async Task RunAsync_UnknownOptionInAConfigFileOnWindows_EchoesTheFilesUtf8Bytes()
    {
        InMemoryDataFileReader configFiles = new();
        configFiles.Files["k.txt"] = Encoding.UTF8.GetBytes("--sélent\n");

        byte[] standardError = await RunUnknownOptionAsync(runsOnWindows: true, ["-K", "k.txt", "http://127.0.0.1/"], configFiles);

        Assert.IsTrue(
            Contains(standardError, Encoding.UTF8.GetBytes("config file option '--sélent'")),
            Convert.ToHexString(standardError));
    }

    [TestMethod]
    public async Task RunAsync_ConfigFileWhoseNameIsNotUtf8_ShowsTheNamesOwnBytes()
    {
        // Surly fitness finding STD-631: curl -K <a, byte E9, b> names the file with the byte E9 (BL-7708).
        InMemoryDataFileReader configFiles = new();
        configFiles.Files["a\uDCE9b"] = "data"u8.ToArray();

        byte[] standardError = await RunUnknownOptionAsync(runsOnWindows: false, ["-K", "a\uDCE9b", "http://127.0.0.1/"], configFiles);

        byte[] expected = [.. "curl: a"u8, 0xE9, .. "b:1 config file option 'data' requires parameter"u8];
        Assert.IsTrue(standardError.AsSpan().StartsWith(expected), Convert.ToHexString(standardError));
    }

    private static Task<byte[]> RunUnknownOptionAsync(bool runsOnWindows) =>
        RunUnknownOptionAsync(runsOnWindows, ["--sélent", "http://127.0.0.1/"], new InMemoryDataFileReader());

    private static async Task<byte[]> RunUnknownOptionAsync(bool runsOnWindows, string[] arguments, InMemoryDataFileReader configFiles)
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
                TerminalColumns.Default,
                configFileReader: configFiles)
            .RunAsync(arguments);

        Assert.AreEqual((int)CurlExitCode.FailedInit, exitCode);
        return standardError.ToArray();
    }

    private static bool Contains(byte[] haystack, byte[] needle) =>
        haystack.AsSpan().IndexOf(needle) >= 0;
}
