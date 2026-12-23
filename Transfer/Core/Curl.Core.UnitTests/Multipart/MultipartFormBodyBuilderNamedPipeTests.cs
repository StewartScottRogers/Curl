using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Core.Multipart;

/// <summary>
/// Pins a Windows named pipe given to <c>-F</c> as measured with curl 8.24.0 (BL-7135, ADR-1774): curl opens it
/// three times - to size it, to see that it opens, and to read it - and each open uses up a server instance, so a
/// pipe with one instance is refused before connecting, one with two fails at the send, and one with three or more is
/// sent chunked from the third.
/// </summary>
[TestClass]
public sealed class MultipartFormBodyBuilderNamedPipeTests
{
    private const string Pipe = @"\\.\pipe\p";

    private const string Payload = "hello";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task BuildAsync_PipeWithThreeInstances_SendsTheThirdOpenChunked()
    {
        FormFileSystem files = new FormFileSystem().WithPipe(Pipe, Payload, instances: 3);

        MultipartFormBuildResult result = await BuildAsync(files);

        Assert.IsNull(result.Body!.Length);
        byte[] buffer = new byte[4096];
        int read = await result.Body.Content.ReadAsync(buffer, TestContext.CancellationToken);
        string body = Encoding.UTF8.GetString(buffer, 0, read);
        Assert.Contains($"\r\n\r\n{Payload}\r\n--B--\r\n", body);
        Assert.HasCount(3, files.Opened);
        Assert.IsTrue(files.Opened[0].IsDisposed);
        Assert.IsTrue(files.Opened[1].IsDisposed);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task BuildAsync_PipeWithOneInstance_IsRefusedBeforeConnecting(bool readFailureWaitsForSend)
    {
        FormFileSystem files = new FormFileSystem().WithPipe(Pipe, Payload, instances: 1);

        MultipartFormBuildResult result = await BuildAsync(files, readFailureWaitsForSend);

        Assert.AreEqual(CurlExitCode.ReadError, result.Failure!.ExitCode);
        Assert.AreEqual("Failed to open/read local data from file/application", result.Failure.ErrorMessage);
        Assert.IsTrue(files.Opened.Single().IsDisposed);
    }

    [TestMethod]
    public async Task BuildAsync_PipeWithTwoInstances_FailsWhenTheSendReadsIt()
    {
        FormFileSystem files = new FormFileSystem().WithPipe(Pipe, Payload, instances: 2);

        MultipartFormBuildResult result = await BuildAsync(files);

        Assert.IsNull(result.Body!.Length);
        RequestBodyReadFailedException failure = await Assert.ThrowsExactlyAsync<RequestBodyReadFailedException>(() => ReadAsync(result));
        Assert.AreEqual("read error getting mime data", failure.Message);
    }

    [TestMethod]
    public async Task BuildAsync_EncodedPipe_IsSentEncoded()
    {
        FormFileSystem files = new FormFileSystem().WithPipe(Pipe, Payload, instances: 3);

        MultipartFormBuildResult result = await BuildAsync(files, encoder: "base64");

        Assert.Contains("\r\n\r\naGVsbG8=\r\n--B--", await ReadAsync(result));
    }

    [TestMethod]
    public async Task BuildAsync_UnseekableFileThatIsNoPipe_IsOpenedOnceAndSentChunked()
    {
        FormFileSystem files = new FormFileSystem().WithUnseekableFile("fifo", Payload);

        MultipartFormBuildResult result = await BuildAsync(files, path: "fifo");

        Assert.IsNull(result.Body!.Length);
        Assert.Contains(Payload, await ReadAsync(result));
        Assert.HasCount(1, files.Opened);
    }

    private async Task<MultipartFormBuildResult> BuildAsync(FormFileSystem files, bool readFailureWaitsForSend = true, string path = Pipe, string? encoder = null)
    {
        MultipartFormBodyBuilder builder = new(files, Encoding.UTF8, () => "B", standardInput: null, WindowsNamedPipePath.IsLocalPipe)
        {
            ReadFailureWaitsForSend = readFailureWaitsForSend,
        };
        MultipartFormPart part = new("f", MultipartFormPartKind.FileUpload, path, null, path, [], [])
        {
            Encoder = encoder,
        };
        return await builder.BuildAsync([part], TestContext.CancellationToken);
    }

    private async Task<string> ReadAsync(MultipartFormBuildResult result)
    {
        using MemoryStream copy = new();
        await result.Body!.Content.CopyToAsync(copy, TestContext.CancellationToken);
        return Encoding.UTF8.GetString(copy.ToArray());
    }
}
