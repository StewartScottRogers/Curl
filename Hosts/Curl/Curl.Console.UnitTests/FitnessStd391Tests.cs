using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins STD-391 in <see cref="CurlCommandRunner" />: <c>%{method}</c> is <c>GET</c> when a transfer failed before
/// libcurl started its request (an unreadable <c>-T</c> or <c>-F</c> file, a malformed URL given to an upload),
/// and the options' method once the request was set up and then failed to connect, as curl 8.23.0 prints it.
/// </summary>
[TestClass]
public sealed class FitnessStd391Tests
{
    private readonly MemoryStream standardOutput = new();

    private readonly InMemoryFileSystem fileSystem = new();

    private readonly RecordingProtocolHandler http =
        RecordingProtocolHandler.Failing("http", CurlExitCode.CouldntConnect, "Failed to connect");

    [TestMethod]
    [DataRow(new[] { "-T", "nofile.txt", "http://h/echo/" }, "GET/26")]
    [DataRow(new[] { "-F", "f=@nofile.txt", "http://h/echo/" }, "GET/26")]
    [DataRow(new[] { "-T", "nofile.txt", "-X", "FOO", "http://h/echo/" }, "FOO/26")]
    [DataRow(new[] { "-T", "sub/f.txt", "http://a b/" }, "GET/3")]
    [DataRow(new[] { "-T", "sub/f.txt", "-X", "FOO", "http://a b/" }, "GET/3")]
    [DataRow(new[] { "-d", "x", "http://a b/" }, "POST/3")]
    [DataRow(new[] { "-I", "http://a b/" }, "HEAD/3")]
    [DataRow(new[] { "-T", "sub/f.txt", "http://h/" }, "PUT/7")]
    [DataRow(new[] { "-d", "x", "http://h/" }, "POST/7")]
    public async Task RunAsync_FailureBeforeOrAfterRequestSetup_PrintsLibcurlsMethod(string[] arguments, string expected)
    {
        fileSystem.UnreadablePaths.Add("nofile.txt");

        await RunAsync(["-s", "-w", "%{method}/%{exitcode}", .. arguments]);

        Assert.AreEqual(expected, StandardOutput);
    }

    private string StandardOutput => Encoding.ASCII.GetString(standardOutput.ToArray());

    private Task<int> RunAsync(IReadOnlyList<string> arguments) =>
        new CurlCommandRunner(
            _ => new TransferDispatch(new ProtocolDispatcher([http])),
            fileSystem,
            fileSystem,
            standardOutput,
            new MemoryStream(),
            new MemoryStream(),
            runsOnWindows: false,
            outputPaths: fileSystem,
            configFileReader: new InMemoryDataFileReader(),
            readEnvironmentVariable: _ => null).RunAsync(arguments);
}
