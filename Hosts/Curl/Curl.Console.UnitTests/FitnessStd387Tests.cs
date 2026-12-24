using System.Text;
using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins STD-387: <c>%{method}</c> of a transfer that failed before a request was sent comes from the options,
/// as libcurl's <c>CURLINFO_EFFECTIVE_METHOD</c> answers it.
/// </summary>
[TestClass]
public sealed class FitnessStd387Tests
{
    [TestMethod]
    [DataRow(new[] { "http://127.0.0.1:1/" }, false, "GET")]
    [DataRow(new[] { "-I", "http://127.0.0.1:1/" }, false, "HEAD")]
    [DataRow(new[] { "-d", "x", "http://127.0.0.1:1/" }, false, "POST")]
    [DataRow(new[] { "-G", "-d", "x", "http://127.0.0.1:1/" }, false, "GET")]
    [DataRow(new[] { "-F", "a=b", "http://127.0.0.1:1/" }, false, "POST")]
    [DataRow(new[] { "-X", "FOO", "http://127.0.0.1:1/" }, false, "FOO")]
    [DataRow(new[] { "http://127.0.0.1:1/x" }, true, "PUT")]
    public void RequestMethodOf_Options_AnswersLibcurlsMethod(string[] arguments, bool uploads, string expected)
    {
        CommandLineOptions options = CommandLineParser.Parse(arguments, _ => true).Options!;

        Assert.AreEqual(expected, CurlCommandRunner.RequestMethodOf(options, uploads));
    }

    [TestMethod]
    [DataRow(new[] { "-T", "sub/f.txt", "http://h/x" }, "PUT/7")]
    [DataRow(new[] { "-d", "x", "http://h/x" }, "POST/7")]
    [DataRow(new[] { "-F", "a=b", "http://h/x" }, "POST/7")]
    [DataRow(new[] { "-I", "http://h/x" }, "HEAD/7")]
    [DataRow(new[] { "http://h/x" }, "GET/7")]
    public async Task RunAsync_ConnectFailureWhoseReportNamesNoMethod_PrintsTheMethodTheOptionsGive(string[] arguments, string expected)
    {
        InMemoryFileSystem fileSystem = new();
        MemoryStream standardOutput = new();
        RecordingProtocolHandler http = new(
            "http",
            _ => ValueTask.FromResult(TransferResult.Failure(CurlExitCode.CouldntConnect, "Failed to connect") with { Report = new TransferReport() }));

        await new CurlCommandRunner(
            _ => new TransferDispatch(new ProtocolDispatcher([http])),
            fileSystem,
            fileSystem,
            standardOutput,
            new MemoryStream(),
            new MemoryStream(),
            runsOnWindows: false,
            outputPaths: fileSystem,
            configFileReader: new InMemoryDataFileReader(),
            readEnvironmentVariable: _ => null).RunAsync(["-s", "-w", "%{method}/%{exitcode}", .. arguments]);

        Assert.AreEqual(expected, Encoding.ASCII.GetString(standardOutput.ToArray()));
    }
}
