using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Core.Multipart;

/// <summary>
/// STD-553 (BL-7043): a form file that exists but cannot be opened (unreadable or locked) is sized and its part's
/// head is sent before the read fails, and an encoded file is read no further than the size it declared, as
/// curl 8.24.0 does.
/// </summary>
[TestClass]
public sealed class MultipartFormBodyBuilderUnopenedFileTests
{
    private const string Boundary = "------------------------AbCdEfGhIjKlMnOpQrStUv";

    private static readonly string[] NoHeaders = [];

    private static readonly MultipartFormPart[] NoParts = [];

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(FileAccessStatus.AccessDenied, null, 5)]
    [DataRow(FileAccessStatus.IoError, null, 5)]
    [DataRow(FileAccessStatus.IoError, "base64", 8)]
    public async Task FileThatExistsButDoesNotOpen_DeclaresItsSizeAndFailsTheReadAtSend(FileAccessStatus status, string? encoder, int dataLength)
    {
        string path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, "hello", TestContext.CancellationToken);
            MultipartFormPart part = new("a", MultipartFormPartKind.FileUpload, path, null, "n", NoHeaders, NoParts) { Encoder = encoder };
            MultipartFormBodyBuilder builder = new(new FormFileSystem().WithFailure(path, status), Encoding.UTF8, () => Boundary)
            {
                ReadFailureWaitsForSend = true,
                UnreadableFileFailsTheRead = false,
            };

            MultipartFormBuildResult result = await builder.BuildAsync([part], TestContext.CancellationToken);

            Assert.IsTrue(result.IsBuilt);
            string encoderHeader = encoder is null ? string.Empty : $"Content-Transfer-Encoding: {encoder}\r\n";
            string head = $"--{Boundary}\r\nContent-Disposition: form-data; name=\"a\"; filename=\"n\"\r\n"
                + $"Content-Type: application/octet-stream\r\n{encoderHeader}\r\n";
            Assert.AreEqual(head.Length + dataLength + $"\r\n--{Boundary}--\r\n".Length, result.Body!.Length);
            byte[] buffer = new byte[1024];
            Assert.AreEqual(head.Length, await result.Body.Content.ReadAsync(buffer, TestContext.CancellationToken));
            RequestBodyReadFailedException failure = await Assert.ThrowsAsync<RequestBodyReadFailedException>(
                async () => await result.Body.Content.ReadExactlyAsync(buffer.AsMemory(0, 1), TestContext.CancellationToken));
            Assert.AreEqual(MultipartFormBodyBuilder.ReadFailedMessage, failure.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("bl7043-no-such-file")]
    public void UnopenedFileLength_PathThatNamesNoFile_IsNone(string path) =>
        Assert.IsNull(UnopenedFileLength.OfExistingFile(path));

    [TestMethod]
    public async Task FileThatOpensButDoesNotRead_FailsWithTheMimeReadError()
    {
        // A byte range another process locked: the file opens, and the read at send time fails.
        FormFileSystem files = new FormFileSystem().WithUnreadableFile("locked");
        MultipartFormPart part = new("a", MultipartFormPartKind.FileUpload, "locked", null, "locked", NoHeaders, NoParts);
        MultipartFormBodyBuilder builder = new(files, Encoding.UTF8, () => Boundary);
        MultipartFormBuildResult result = await builder.BuildAsync([part], TestContext.CancellationToken);

        RequestBodyReadFailedException failure = await Assert.ThrowsAsync<RequestBodyReadFailedException>(
            () => result.Body!.Content.CopyToAsync(Stream.Null, TestContext.CancellationToken));

        Assert.AreEqual(MultipartFormBodyBuilder.ReadFailedMessage, failure.Message);
    }

    [TestMethod]
    public async Task EncodedFileThatDeclaresLessThanItHolds_IsReadOnlyToItsDeclaredSize()
    {
        // A Linux /proc file: stat and the open both say zero bytes, though reading gives more.
        FormFileSystem files = new FormFileSystem().WithFile("version", "Linux version");
        MultipartFormPart part = new("a", MultipartFormPartKind.FileUpload, "version", null, "version", NoHeaders, NoParts) { Encoder = "base64" };
        MultipartFormBodyBuilder builder = new(files, Encoding.UTF8, () => Boundary, seekableFileLength: (_, _) => 0);

        MultipartFormBuildResult result = await builder.BuildAsync([part], TestContext.CancellationToken);

        using MemoryStream copy = new();
        await result.Body!.Content.CopyToAsync(copy, TestContext.CancellationToken);
        string sent = Encoding.UTF8.GetString(copy.ToArray());
        Assert.EndsWith($"Content-Transfer-Encoding: base64\r\n\r\n\r\n--{Boundary}--\r\n", sent);
        Assert.AreEqual(result.Body.Length, copy.Length);
    }
}
