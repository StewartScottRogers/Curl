using System.Text;
using Curl.Authentication;
using Curl.Core;
using Curl.Engine;
using Curl.Original.Protocol.Http;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins STD-535 (BL-7008) in <see cref="CurlCommandRunner" />: off Windows <c>--no-clobber</c> takes a directory for a
/// taken name and saves to the next free numbered one, as curl 8.18.0 on Linux does; on Windows curl 8.23.0 gives up
/// with exit 23, its exclusive create of a directory failing with <c>EACCES</c>.
/// </summary>
[TestClass]
public sealed class NoClobberDirectoryNameTests
{
    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    private readonly InMemoryFileSystem fileSystem = new()
    {
        UnwritablePaths = { "d", "d.1" },
        UnwritableStatus = FileAccessStatus.IsDirectory,
    };

    [TestMethod]
    [DataRow("-o", "d", "http://127.0.0.1:20200/e")]
    [DataRow("-J", "-O", "http://127.0.0.1:20200/d")]
    public async Task RunAsync_NoClobberNameIsADirectoryOffWindows_SavesTheNextFreeNumberedName(params string[] output)
    {
        int exitCode = await RunAsync(runsOnWindows: false, ["-sS", "--no-clobber", .. output, "-w", "%{filename_effective}"]);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("d.2", Encoding.UTF8.GetString(standardOutput.ToArray()));
        Assert.IsTrue(fileSystem.Written.ContainsKey("d.2"));
    }

    [TestMethod]
    public async Task RunAsync_NoClobberNameIsADirectoryOnWindows_FailsToWrite()
    {
        int exitCode = await RunAsync(runsOnWindows: true, ["-sS", "--no-clobber", "-o", "d", "http://127.0.0.1:20200/e"]);

        Assert.AreEqual(23, exitCode);
        Assert.IsFalse(fileSystem.Written.ContainsKey("d.2"));
    }

    private Task<int> RunAsync(bool runsOnWindows, IReadOnlyList<string> arguments)
    {
        ScriptedConnector server = new(["HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nhi"u8.ToArray()]);
        HttpProtocolHandler http = new(server, new BasicAndBearerAuthenticator(CredentialEncoding.CommandLineText));

        return new CurlCommandRunner(
            _ => new TransferDispatch(new ProtocolDispatcher([http])),
            fileSystem,
            fileSystem,
            standardOutput,
            standardError,
            new MemoryStream(),
            runsOnWindows: runsOnWindows,
            outputPaths: fileSystem,
            configFileReader: new InMemoryDataFileReader(),
            readEnvironmentVariable: _ => null).RunAsync(arguments);
    }
}
