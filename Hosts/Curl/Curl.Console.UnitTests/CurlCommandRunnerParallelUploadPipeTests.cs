using System.Text;

using Curl.Core;
using Curl.Core.Multipart;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins that under <c>-Z</c> a first-batch <c>-T</c> or <c>-F</c> file that cannot be sought, as a named pipe cannot,
/// is not consumed by the batch set-up: the open made while the batch is set up is the one its transfer sends
/// (BL-6173, BL-6179).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerParallelUploadPipeTests
{
    private const string FromTheWriter = "from the writer";

    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    private readonly InMemoryFileSystem files = new() { ReadContent = Encoding.UTF8.GetBytes(FromTheWriter) };

    private readonly List<string> uploaded = [];

    public CurlCommandRunnerParallelUploadPipeTests() => files.UnseekablePaths.Add("pipe");

    [TestMethod]
    public async Task RunAsync_FirstBatchUploadFileCannotBeSought_OpensItOnceAndUploadsItsBytes()
    {
        int exitCode = await RunAsync(["-Z", "-sS", "-T", "pipe", "http://h.test/a"]);

        Assert.AreEqual(0, exitCode);
        CollectionAssert.AreEqual(new[] { "pipe" }, files.ReadPaths);
        CollectionAssert.AreEqual(new[] { FromTheWriter }, uploaded);
        Assert.IsFalse(files.UnseekableReads.Single().CanRead);
    }

    [TestMethod]
    public async Task RunAsync_BatchAbandonedAfterAnUnseekableUploadFileOpened_ClosesIt()
    {
        files.UnreadablePaths.Add("nofile");

        int exitCode = await RunAsync(
            ["-Z", "-sS", "-T", "pipe", "http://h.test/ok", "--next", "-sS", "-T", "nofile", "http://h.test/a"]);

        Assert.AreEqual(26, exitCode);
        Assert.IsEmpty(uploaded);
        Assert.IsFalse(files.UnseekableReads.Single().CanRead);
    }

    [TestMethod]
    public async Task RunAsync_BatchAbandonedUnderLibcurl_DoesNotOpenTheUnseekableUploadFileAgain()
    {
        files.UnreadablePaths.Add("nofile");

        int exitCode = await RunAsync(
            ["-Z", "-sS", "--libcurl", "source.c", "-T", "pipe", "http://h.test/ok", "--next", "-sS", "-T", "nofile", "http://h.test/a"]);

        Assert.AreEqual(26, exitCode);
        Assert.AreEqual(1, files.ReadPaths.Count(path => path == "pipe"));
        string source = Encoding.UTF8.GetString(files.Written["source.c"].ToArray());
        Assert.Contains("http://h.test/ok", source);
        Assert.DoesNotContain("CURLOPT_INFILESIZE_LARGE", source);
    }

    [TestMethod]
    public async Task RunAsync_FirstBatchUploadFileCannotBeSoughtUnderTrace_OpensItOnceAndUploadsItsBytes()
    {
        int exitCode = await RunAsync(["-Z", "-sS", "--trace", "t.txt", "-T", "pipe", "http://h.test/a"]);

        Assert.AreEqual(0, exitCode);
        CollectionAssert.AreEqual(new[] { "pipe" }, files.ReadPaths);
        CollectionAssert.AreEqual(new[] { FromTheWriter }, uploaded);
        Assert.IsFalse(files.UnseekableReads.Single().CanRead);
    }

    [TestMethod]
    public async Task RunAsync_TracedBatchAbandonedAfterAnUnseekableUploadFileOpenedUnderLibcurl_OpensItOnceAndClosesIt()
    {
        files.UnwritablePaths.Add("head");

        int exitCode = await RunAsync(
            ["-Z", "-sS", "--trace", "t.txt", "--libcurl", "source.c", "-T", "pipe", "http://h.test/ok", "--next", "-sS", "-D", "head", "http://h.test/a"]);

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual(1, files.ReadPaths.Count(path => path == "pipe"));
        Assert.IsFalse(files.UnseekableReads.Single().CanRead);
    }

    [TestMethod]
    public async Task RunAsync_FirstBatchFormFileCannotBeSought_OpensItOnceAndSendsItsBytes()
    {
        int exitCode = await RunAsync(["-Z", "-sS", "-F", "f=@pipe", "http://h.test/a"]);

        Assert.AreEqual(0, exitCode);
        CollectionAssert.AreEqual(new[] { "pipe" }, files.ReadPaths);
        Assert.Contains(FromTheWriter, uploaded.Single());
        Assert.IsFalse(files.UnseekableReads.Single().CanRead);
    }

    [TestMethod]
    public async Task RunAsync_FirstBatchGlobSharesAnUnseekableFormFile_OpensItOnlyForEachSend()
    {
        int exitCode = await RunAsync(["-Z", "-sS", "-F", "f=@pipe", "http://h.test/{a,b}"]);

        Assert.AreEqual(0, exitCode);
        CollectionAssert.AreEqual(new[] { "pipe", "pipe" }, files.ReadPaths);
        Assert.HasCount(2, uploaded);
        Assert.IsTrue(uploaded.All(body => body.Contains(FromTheWriter, StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task RunAsync_BatchAbandonedAfterAnUnseekableFormFileOpened_ClosesIt()
    {
        files.UnreadablePaths.Add("nofile");

        int exitCode = await RunAsync(
            ["-Z", "-sS", "-F", "f=@pipe", "http://h.test/ok", "--next", "-sS", "-F", "f=@nofile", "http://h.test/a"]);

        Assert.AreEqual(26, exitCode);
        Assert.IsEmpty(uploaded);
        Assert.AreEqual(1, files.ReadPaths.Count(path => path == "pipe"));
        Assert.IsFalse(files.UnseekableReads.Single().CanRead);
    }

    private async Task<int> RunAsync(string[] arguments)
    {
        RecordingProtocolHandler http = new("http", async context =>
        {
            using MemoryStream received = new();
            Stream sent = context.Upload ?? ((StreamBody)context.Http!.Body!).Content;
            await sent.CopyToAsync(received, context.CancellationToken);
            uploaded.Add(Encoding.UTF8.GetString(received.ToArray()));
            return TransferResult.Success(0);
        });

        return await new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([http])),
                files,
                files,
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: true,
                outputPaths: files,
                formBodyBuilder: new MultipartFormBodyBuilder(files, Encoding.UTF8, () => "boundary", unseekableFileLength: _ => null))
            .RunAsync(arguments);
    }
}
