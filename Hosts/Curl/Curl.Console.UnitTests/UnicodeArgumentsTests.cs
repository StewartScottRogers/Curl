using System.Text;
using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// STD-286 (BL-6384, ADR-1542): Windows' own curl 8.23.0 (<c>C:\Windows\System32\curl.exe</c>, a Unicode
/// build) reads its arguments as UTF-16 and uses them as UTF-8. Measured with <c>Record-CurlExchange.ps1</c>
/// on 2026-12-04: <c>curl -s -d "v=日本" -H "X-J: 日本" "http://127.0.0.1:P/echo?q=日本"</c> sends
/// <c>e6 97 a5 e6 9c ac</c> in the query, the header and the body; <c>-o 日本.txt</c> and
/// <c>--create-dirs -o 日本/語/f.txt</c> create those names; and <c>curl --日本</c> echoes the option in UTF-8 on
/// standard error. The runner is built as the Windows build over in-memory files, so these pass on every host.
/// </summary>
[TestClass]
public sealed class UnicodeArgumentsTests
{
    private const string Url = "http://127.0.0.1/bin";

    private static readonly byte[] Nihon = [0xE6, 0x97, 0xA5, 0xE6, 0x9C, 0xAC];

    private readonly MemoryStream standardError = new();
    private readonly InMemoryFileSystem fileSystem = new();
    private readonly InMemoryDataFileReader configFiles = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task RunAsync_NonAsciiQueryHeaderAndDataOnWindows_SendsTheirUtf8Bytes()
    {
        ScriptedConnector server = new([Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n")]);

        int exitCode = await new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher(
                    EngineComposition.CreateProtocolHandlers(server, new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"), new PassThroughTlsProvider(), new LoopbackDnsResolver()))),
                fileSystem,
                fileSystem,
                new MemoryStream(),
                standardError,
                new MemoryStream(),
                runsOnWindows: true,
                parsesAsWindowsBuild: true)
            .RunAsync(["-s", "-d", "v=日本", "-H", "X-J: 日本", "http://127.0.0.1:18233/echo?q=日本"]);

        string request = Encoding.Latin1.GetString(server.Written);
        string nihon = Encoding.Latin1.GetString(Nihon);
        Diagnostics.Bytes("request", server.Written);
        Assert.AreEqual(0, exitCode);
        StringAssert.StartsWith(request, "POST /echo?q=" + nihon + " HTTP/1.1\r\n");
        Assert.Contains("\r\nX-J: " + nihon + "\r\n", request);
        StringAssert.EndsWith(request, "\r\n\r\nv=" + nihon);
    }

    [TestMethod]
    public async Task RunAsync_OutputNameOutsideAnyAnsiCodePageOnWindows_WritesTheUnicodeName()
    {
        int exitCode = await RunAsync(["-s", "-o", "日本.txt", Url]);

        Assert.AreEqual(0, exitCode);
        CollectionAssert.AreEquivalent(new[] { "日本.txt" }, fileSystem.Written.Keys.ToArray());
        Assert.AreEqual(0, standardError.Length);
    }

    [TestMethod]
    public async Task RunAsync_CreateDirsWithUnicodeNamesOnWindows_WritesTheUnicodePath()
    {
        int exitCode = await RunAsync(["-s", "--create-dirs", "-o", "日本/語/f.txt", Url]);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("日本/語/f.txt", fileSystem.Written.Keys.Single());
    }

    [TestMethod]
    public async Task RunAsync_UnopenableUnicodeUploadNameOnWindows_EchoesTheNameInUtf8()
    {
        fileSystem.UnreadablePaths.Add("日本.txt");

        int exitCode = await RunAsync(["-sS", "-T", "日本.txt", Url]);

        Assert.AreEqual((int)CurlExitCode.ReadError, exitCode);
        StringAssert.StartsWith(Encoding.UTF8.GetString(standardError.ToArray()), "curl: cannot open '日本.txt'");
    }

    [TestMethod]
    public async Task RunAsync_UnknownUnicodeOptionOnWindows_EchoesItInUtf8()
    {
        int exitCode = await RunAsync(["--日本"]);

        Assert.AreEqual((int)CurlExitCode.FailedInit, exitCode);
        byte[] expected = [.. "curl: option --"u8, .. Nihon, .. ": is unknown"u8];
        byte[] written = standardError.ToArray();
        Diagnostics.Bytes("standard error", written);
        CollectionAssert.AreEqual(expected, written[..expected.Length]);
    }

    [TestMethod]
    public async Task RunAsync_OutputInUtf8ConfigFileOnWindows_CreatesTheUnicodeName()
    {
        configFiles.Files["c.cfg"] = Encoding.UTF8.GetBytes("output = \"café.bin\"\n");

        int exitCode = await RunAsync(["-s", "-K", "c.cfg", Url]);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("café.bin", fileSystem.Written.Keys.Single());
    }

    private async Task<int> RunAsync(IReadOnlyList<string> arguments) =>
        await new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([RecordingProtocolHandler.WritingPath("http")])),
                fileSystem,
                fileSystem,
                new MemoryStream(),
                standardError,
                new MemoryStream(),
                runsOnWindows: true,
                configFileReader: configFiles,
                defaultConfigFileSearch: new DefaultConfigFileSearch(_ => null, isWindows: true, executableDirectory: null, accountHomeDirectory: null),
                parsesAsWindowsBuild: true)
            .RunAsync(arguments);
}
