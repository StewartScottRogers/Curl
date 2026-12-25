using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins CGR-175 (BL-3704, ADR-0958): <c>-F f=@-</c> shared by two URLs. Serially the second transfer finds standard
/// input drained; it connects, sends the form up to where the input would start and fails with exit 26, as curl
/// 8.24.0 does (BL-7204, ADR-1901). Under <c>-Z</c> only the option group's last URL sends the form and every
/// earlier one an empty body.
/// </summary>
[TestClass]
public sealed class Cgr175Tests
{
    private readonly InMemoryFileSystem files = new();

    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task RunAsync_StandardInputFormForTwoUrls_FailsTheSecondWhileSending()
    {
        (int exitCode, string stdout, string stderr, List<long> sent) = await RunAsync(
            "-F", "f=@-", "http://127.0.0.1:22000/a", "http://127.0.0.1:22000/b");

        Diagnostics.Assert("exit code", 26, exitCode);
        Diagnostics.Diff("stderr", "curl: (26) read error getting mime data\n", stderr);
        Assert.AreEqual(26, exitCode);
        Assert.StartsWith("body /a\n0 0 200 176\n1 26 000 ", stdout);
        Assert.AreEqual("curl: (26) read error getting mime data\n", stderr);
        CollectionAssert.AreEqual(new long[] { 176, 176 }, sent);
    }

    [TestMethod]
    public async Task RunAsync_StandardInputFormWhoseSecondUrlRefusesTheConnection_ExitsWithTheConnectFailure()
    {
        (int exitCode, _, string stderr, _) = await RunAsync(
            "-F", "f=@-", "http://127.0.0.1:22000/a", "http://127.0.0.1:22000/refused");

        Diagnostics.Assert("exit code", 7, exitCode);
        Assert.AreEqual(7, exitCode);
        Assert.AreEqual("curl: (7) refused\n", stderr);
    }

    [TestMethod]
    public async Task RunAsync_TextFormForTwoUrls_SendsItToBoth()
    {
        (int exitCode, string stdout, _, List<long> sent) = await RunAsync(
            "-F", "f=value", "http://127.0.0.1:22000/a", "http://127.0.0.1:22000/b");

        Diagnostics.Diff("stdout", "body /a\n0 0 200 153\nbody /b\n1 0 200 153\n", stdout);
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("body /a\n0 0 200 153\nbody /b\n1 0 200 153\n", stdout);
        CollectionAssert.AreEqual(new long[] { 153, 153 }, sent);
    }

    [TestMethod]
    public async Task RunAsync_ParallelStandardInputFormForTwoUrls_SendsItOnlyToTheLast()
    {
        (int exitCode, _, string stderr, List<long> sent) = await RunAsync(
            "-Z", "--parallel-immediate", "--parallel-max", "1",
            "-F", "f=@-", "http://127.0.0.1:22000/a", "http://127.0.0.1:22000/b");

        Diagnostics.Assert("bodies sent", "0, 176", string.Join(", ", sent));
        Assert.AreEqual(0, exitCode, stderr);
        CollectionAssert.AreEqual(new long[] { 0, 176 }, sent);
    }

    [TestMethod]
    public async Task RunAsync_ParallelFormWithMissingFileForThreeUrls_SendsNothingAndReportsExit26OnceForTheFirst()
    {
        (int exitCode, string stdout, string stderr, List<long> sent) = await RunAsync(
            "-Z", "-F", "a=b", "-F", "f=@nofile.txt",
            "http://127.0.0.1:22000/a", "http://127.0.0.1:22000/b", "http://127.0.0.1:22000/c");

        Diagnostics.Assert("bodies sent", string.Empty, string.Join(", ", sent));
        Assert.AreEqual(26, exitCode);
        Assert.IsEmpty(sent);
        Assert.AreEqual("0 26 000 0\n", stdout.ReplaceLineEndings("\n"));
        Assert.Contains("curl: (26) Failed to open/read local data from file/application", stderr);
        Assert.AreEqual(1, stderr.Split("curl: (26)").Length - 1);
    }

    [TestMethod]
    public async Task RunAsync_ParallelFormWithMissingFile_ReportsConnectionAndTransferIdsAsMinusOne()
    {
        (_, string stdout, _, _) = await RunAsync(
            "-w", "%{conn_id}|%{xfer_id}|%{errormsg}\n", "-Z", "-F", "f=@nofile.txt",
            "http://127.0.0.1:22000/a", "http://127.0.0.1:22000/b");

        Assert.AreEqual("-1|-1|Failed to open/read local data from file/application\n", stdout.ReplaceLineEndings("\n"));
    }

    [TestMethod]
    public async Task RunAsync_ParallelMissingFileFormInFirstGroup_StopsTheLaterGroupToo()
    {
        (int exitCode, _, _, List<long> sent) = await RunAsync(
            "-Z", "-F", "f=@nofile.txt", "http://127.0.0.1:22000/a",
            "--next", "-F", "f=present", "http://127.0.0.1:22000/b");

        Assert.AreEqual(26, exitCode);
        Assert.IsEmpty(sent);
    }
    // STD-228 (BL-6025): curl 8.22.0 abandons the batch at the failing group's first URL, so it reports every
    // earlier group's transfer and that one, and nothing after it (measured 2026-11-26).
    [TestMethod]
    [DataRow("a", "e", "", "0 26 000 0\n1 26 000 0\n", DisplayName = "One URL in each group")]
    [DataRow("a b", "e", "", "0 26 000 0\n1 26 000 0\n2 26 000 0\n", DisplayName = "Two URLs before the failing group")]
    [DataRow("a", "e g", "", "0 26 000 0\n1 26 000 0\n", DisplayName = "Two URLs in the failing group")]
    [DataRow("a", "e", "h", "0 26 000 0\n1 26 000 0\n", DisplayName = "A group after the failing one")]
    public async Task RunAsync_ParallelMissingFileFormInLaterGroup_ReportsThroughThatGroupsFirstUrl(
        string earlierUrls, string failingUrls, string laterUrls, string expectedStdout)
    {
        const string Template = "%{urlnum} %{exitcode} %{http_code} %{size_upload}\n";
        string[] later = laterUrls.Length == 0 ? [] : ["--next", "-w", Template, .. UrlsOf(laterUrls)];

        (int exitCode, string stdout, string stderr, List<long> sent) = await RunAsync(
        [
            "-Z", .. UrlsOf(earlierUrls),
            "--next", "-w", Template, "-F", "f=@nofile.txt", .. UrlsOf(failingUrls),
            .. later,
        ]);

        Diagnostics.Diff("stdout", expectedStdout, stdout.ReplaceLineEndings("\n"));
        Assert.AreEqual(26, exitCode);
        Assert.IsEmpty(sent);
        Assert.AreEqual(expectedStdout, stdout.ReplaceLineEndings("\n"));
        Assert.AreEqual(
            string.Concat(Enumerable.Repeat(
                "curl: (26) Failed to open/read local data from file/application\n",
                expectedStdout.Count(character => character == '\n'))),
            stderr);
    }

    private static IEnumerable<string> UrlsOf(string paths) =>
        paths.Split(' ').Select(path => $"http://127.0.0.1:22000/{path}");

    // BL-6043: curl 8.22.0 checks the form while setting up the group's first URL, so a batch holding that URL and
    // not the group's last one is abandoned too (measured 2026-11-26).
    [TestMethod]
    [DataRow("1", "a", "e g", "0 26 000 0\n1 26 000 0\n", DisplayName = "The first URL is the batch's extra one")]
    [DataRow("2", "a", "e g h", "0 26 000 0\n1 26 000 0\n", DisplayName = "The group's last URL is past the batch")]
    public async Task RunAsync_ParallelMissingFileFormWhoseGroupRunsPastTheBatch_SendsNothing(
        string parallelMax, string earlierUrls, string failingUrls, string expectedStdout)
    {
        (int exitCode, string stdout, string stderr, List<long> sent) = await RunAsync(
        [
            "-Z", "--parallel-max", parallelMax, .. UrlsOf(earlierUrls),
            "--next", "-w", "%{urlnum} %{exitcode} %{http_code} %{size_upload}\n", "-F", "f=@nofile.txt",
            .. UrlsOf(failingUrls),
        ]);

        Diagnostics.Diff("stdout", expectedStdout, stdout.ReplaceLineEndings("\n"));
        Assert.AreEqual(26, exitCode);
        Assert.IsEmpty(sent);
        Assert.AreEqual(expectedStdout, stdout.ReplaceLineEndings("\n"));
        Assert.AreEqual(2, stderr.Split("curl: (26)").Length - 1);
    }

    // BL-6043: only the transfer whose file cannot be opened has no xfer_id; the earlier ones of the batch keep
    // theirs, and none has a connection (curl 8.22.0, measured 2026-11-26, for -F and -T alike).
    [TestMethod]
    [DataRow("-F", "f=@nofile.txt", DisplayName = "A -F file that cannot be opened")]
    [DataRow("-T", "nofile.txt", DisplayName = "A -T file that cannot be opened")]
    public async Task RunAsync_ParallelMissingFileInLaterGroup_ReportsTheEarlierTransfersIds(string option, string value)
    {
        const string Template = "%{conn_id} %{xfer_id}\n";
        files.UnreadablePaths.Add("nofile.txt");

        (int exitCode, string stdout, _, List<long> sent) = await RunAsync(
            "-Z", "-w", Template, "http://127.0.0.1:22000/a", "http://127.0.0.1:22000/b",
            "--next", "-w", Template, option, value, "http://127.0.0.1:22000/e");

        // RunAsync's own -w, in the first group, gives way to the later -w of that group.
        Diagnostics.Diff("stdout", "-1 0\n-1 1\n-1 -1\n", stdout.ReplaceLineEndings("\n"));
        Assert.AreEqual(26, exitCode);
        Assert.IsEmpty(sent);
        Assert.AreEqual("-1 0\n-1 1\n-1 -1\n", stdout.ReplaceLineEndings("\n"));
    }

    [TestMethod]
    public async Task RunAsync_ParallelTextFormForTwoUrls_SetsTheLastFormUpAndSendsItOnlyToTheLast()
    {
        (int exitCode, _, string stderr, List<long> sent) = await RunAsync(
            "-Z", "-F", "f=value", "http://127.0.0.1:22000/a", "http://127.0.0.1:22000/b");

        Assert.AreEqual(0, exitCode, stderr);
        CollectionAssert.AreEquivalent(new long[] { 0, 153 }, sent);
    }
    [TestMethod]
    public async Task RunAsync_FormWithMissingFile_ReportsMinusOneIds()
    {
        (int exitCode, string stdout, _, List<long> sent) = await RunAsync(
            "-w", "%{conn_id} %{xfer_id} %{exitcode}\n", "-F", "f=@nofile.txt", "http://127.0.0.1:22000/a");

        Assert.AreEqual(26, exitCode);
        Assert.IsEmpty(sent);
        Assert.AreEqual("-1 -1 26\n", stdout.ReplaceLineEndings("\n"));
    }

    [TestMethod]
    public async Task RunAsync_FormWithMissingFileBeforeNext_StopsTheRun()
    {
        (int exitCode, string stdout, _, List<long> sent) = await RunAsync(
            "-w", "%{conn_id} %{xfer_id} %{exitcode}\n", "-F", "f=@nofile.txt", "http://127.0.0.1:22000/a",
            "--next", "-w", "%{conn_id} %{xfer_id} %{exitcode}\n", "http://127.0.0.1:22000/b");

        Assert.AreEqual(26, exitCode);
        Assert.IsEmpty(sent);
        Assert.AreEqual("-1 -1 26\n", stdout.ReplaceLineEndings("\n"));
    }

    private async Task<(int ExitCode, string Stdout, string Stderr, List<long> Sent)> RunAsync(params string[] form)
    {
        List<long> sent = [];
        RecordingProtocolHandler http = new("http", async context =>
        {
            long length = context.Http?.Body switch
            {
                StreamBody stream => stream.Length.GetValueOrDefault(),
                BytesBody bytes => bytes.Content.Length,
                _ => -1,
            };
            lock (sent)
            {
                sent.Add(length);
            }

            if (context.Url.AbsolutePath == "/refused")
            {
                return TransferResult.Failure(CurlExitCode.CouldntConnect, "refused");
            }

            if (context.Http?.Body is StreamBody form)
            {
                try
                {
                    await form.Content.CopyToAsync(Stream.Null, context.CancellationToken);
                }
                catch (RequestBodyReadFailedException failed)
                {
                    return TransferResult.Failure(failed.ExitCode, failed.Message);
                }
            }

            context.Events.ReportResponseHeader("HTTP/1.1 200 OK\r\n"u8);
            byte[] body = Encoding.ASCII.GetBytes($"body {context.Url.AbsolutePath}\n");
            await context.Output.WriteAsync(body, context.CancellationToken);
            return TransferResult.Success(body.Length) with { Report = new TransferReport { ResponseCode = 200, UploadSize = length } };
        });
        string[] arguments = ["-sS", "-w", "%{urlnum} %{exitcode} %{http_code} %{size_upload}\n", .. form];
        Diagnostics.Arrange("arguments", string.Join(' ', arguments));

        int exitCode = await new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([http])),
                files,
                files,
                standardOutput,
                standardError,
                new MemoryStream("STDIN-DATA-123"u8.ToArray()),
                runsOnWindows: false,
                outputPaths: files)
            .RunAsync(arguments);
        string stdout = Encoding.UTF8.GetString(standardOutput.ToArray());
        string stderr = Encoding.UTF8.GetString(standardError.ToArray()).ReplaceLineEndings("\n");
        Diagnostics.Act("exit code, stdout, stderr", $"{exitCode} [{stdout}] [{stderr}]");
        return (exitCode, stdout, stderr, sent);
    }
}
