using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins STD-418: <c>%{scheme}</c> is empty when <c>--disallow-username-in-url</c> rejects the URL (exit 67), as
/// curl 8.23.0 prints it, while a rejection that is not that one keeps the URL's scheme.
/// </summary>
[TestClass]
public sealed class FitnessStd418Tests
{
    [TestMethod]
    [DataRow("pop3://u:p@127.0.0.1:1/", "[67 s=]")]
    [DataRow("imap://u:p@127.0.0.1:1/", "[67 s=]")]
    [DataRow("http://u:p@127.0.0.1:1/", "[67 s=]")]
    public async Task RunAsync_UsernameInUrlDisallowed_PrintsNoScheme(string url, string expected)
    {
        MemoryStream standardOutput = new();
        string scheme = url[..url.IndexOf(':')];
        RecordingProtocolHandler handler = new(scheme, _ => ValueTask.FromResult(TransferResult.Success(0)));

        await new CurlCommandRunner(
            _ => new TransferDispatch(new ProtocolDispatcher([handler])),
            new InMemoryFileSystem(),
            new InMemoryFileSystem(),
            standardOutput,
            new MemoryStream(),
            new MemoryStream(),
            runsOnWindows: false,
            outputPaths: new InMemoryFileSystem(),
            configFileReader: new InMemoryDataFileReader(),
            readEnvironmentVariable: _ => null).RunAsync(["-sS", "--disallow-username-in-url", "-w", "[%{exitcode} s=%{scheme}]", url]);

        Assert.AreEqual(expected, Encoding.ASCII.GetString(standardOutput.ToArray()));
    }
}
