using System.Text;

using Curl.Core;
using Curl.Core.Multipart;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins that under a <c>--trace</c> option a <c>-F</c> file that cannot be sought, as a named pipe cannot, is not
/// consumed while the form files are sized: the open made before the trace file opens is the one sent (BL-6184).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerFormTracePipeTests
{
    private const string FromTheWriter = "from the writer";

    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    private readonly InMemoryFileSystem files = new() { ReadContent = Encoding.UTF8.GetBytes(FromTheWriter) };

    private readonly List<string> sent = [];

    public CurlCommandRunnerFormTracePipeTests() => files.UnseekablePaths.Add("pipe");

    [TestMethod]
    [DataRow("--trace")]
    [DataRow("--trace-ascii")]
    public async Task RunAsync_FormFileCannotBeSoughtUnderTrace_OpensItOnceAndSendsItsBytes(string traceOption)
    {
        int exitCode = await RunAsync(["-sS", traceOption, "t.txt", "-F", "f=@pipe", "http://h.test/a"]);

        Assert.AreEqual(0, exitCode);
        CollectionAssert.AreEqual(new[] { "pipe" }, files.ReadPaths);
        Assert.Contains(FromTheWriter, sent.Single());
        Assert.IsFalse(files.UnseekableReads.Single().CanRead);
    }

    [TestMethod]
    public async Task RunAsync_FirstBatchFormFileCannotBeSoughtUnderTrace_OpensItOnceAndSendsItsBytes()
    {
        int exitCode = await RunAsync(["-Z", "-sS", "--trace", "t.txt", "-F", "f=<pipe", "http://h.test/a"]);

        Assert.AreEqual(0, exitCode);
        CollectionAssert.AreEqual(new[] { "pipe" }, files.ReadPaths);
        Assert.Contains(FromTheWriter, sent.Single());
        Assert.IsFalse(files.UnseekableReads.Single().CanRead);
    }

    [TestMethod]
    public async Task RunAsync_TwoPartsNameOneUnseekableFileUnderTrace_OpensItOncePerPart()
    {
        int exitCode = await RunAsync(["-sS", "--trace", "t.txt", "-F", "f=@pipe", "-F", "g=@pipe", "http://h.test/a"]);

        Assert.AreEqual(0, exitCode);
        CollectionAssert.AreEqual(new[] { "pipe", "pipe" }, files.ReadPaths);
        Assert.AreEqual(3, sent.Single().Split(FromTheWriter).Length);
        Assert.IsTrue(files.UnseekableReads.All(read => !read.CanRead));
    }

    [TestMethod]
    public async Task RunAsync_NoFormBuiltAfterAnUnseekableFileOpenedUnderTrace_ClosesIt()
    {
        files.UnwritablePaths.Add("head");

        int exitCode = await RunAsync(["-sS", "--trace", "t.txt", "-D", "head", "-F", "f=@pipe", "http://h.test/a"]);

        Assert.AreEqual(23, exitCode);
        Assert.IsEmpty(sent);
        CollectionAssert.AreEqual(new[] { "pipe" }, files.ReadPaths);
        Assert.IsFalse(files.UnseekableReads.Single().CanRead);
    }

    private async Task<int> RunAsync(string[] arguments)
    {
        RecordingProtocolHandler http = new("http", async context =>
        {
            using MemoryStream received = new();
            await ((StreamBody)context.Http!.Body!).Content.CopyToAsync(received, context.CancellationToken);
            sent.Add(Encoding.UTF8.GetString(received.ToArray()));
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
