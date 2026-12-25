using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins STD-417: <c>%{method}</c> of a mail transfer (SMTP, IMAP, POP3) whose report names no method holds the
/// method its options give (<c>-d</c> is <c>POST</c>, <c>-I</c> is <c>HEAD</c>), on success and on failure, as
/// curl 8.23.0 prints it.
/// </summary>
[TestClass]
public sealed class FitnessStd417Tests
{
    [TestMethod]
    [DataRow("imap://u:p@h/INBOX/;UID=1", new[] { "-d", "x" }, true, "POST/0")]
    [DataRow("pop3://u:p@h/1", new[] { "-d", "x" }, true, "POST/0")]
    [DataRow("pop3://u:p@h/1", new[] { "-I" }, true, "HEAD/0")]
    [DataRow("smtp://h/h", new[] { "-I" }, true, "HEAD/0")]
    [DataRow("pop3://u:p@h/1", new string[0], true, "GET/0")]
    [DataRow("imap://u:p@h/INBOX/;UID=1", new[] { "-d", "x" }, false, "POST/7")]
    [DataRow("pop3://u:p@h/1", new[] { "-I" }, false, "HEAD/7")]
    [DataRow("smtp://h/h", new[] { "-I" }, false, "HEAD/7")]
    [DataRow("smtp://h/h", new[] { "-F", "a=b" }, false, "POST/7")]
    [DataRow("smtp://h/h", new[] { "-T", "sub/f.txt" }, false, "PUT/7")]
    [DataRow("smtp://h/h", new[] { "-T", "nofile.txt" }, false, "GET/26")]
    [DataRow("smtp://h/h", new[] { "-F", "=<nofile.txt" }, false, "GET/26")]
    public async Task RunAsync_MailTransferWhoseReportNamesNoMethod_PrintsTheMethodTheOptionsGive(
        string url,
        string[] options,
        bool succeeds,
        string expected)
    {
        InMemoryFileSystem fileSystem = new();
        fileSystem.UnreadablePaths.Add("nofile.txt");
        MemoryStream standardOutput = new();
        string scheme = url[..url.IndexOf(':')];
        RecordingProtocolHandler handler = new(
            scheme,
            _ => ValueTask.FromResult(
                (succeeds ? TransferResult.Success(0) : TransferResult.Failure(CurlExitCode.CouldntConnect, "Failed to connect"))
                with
                { Report = new TransferReport() }));

        await new CurlCommandRunner(
            _ => new TransferDispatch(new ProtocolDispatcher([handler])),
            fileSystem,
            fileSystem,
            standardOutput,
            new MemoryStream(),
            new MemoryStream(),
            runsOnWindows: false,
            outputPaths: fileSystem,
            configFileReader: new InMemoryDataFileReader(),
            readEnvironmentVariable: _ => null).RunAsync(["-s", "-w", "%{method}/%{exitcode}", .. options, url]);

        Assert.AreEqual(expected, Encoding.ASCII.GetString(standardOutput.ToArray()));
    }
}

