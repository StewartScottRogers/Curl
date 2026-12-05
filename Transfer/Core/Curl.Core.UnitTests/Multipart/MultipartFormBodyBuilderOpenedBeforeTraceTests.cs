using System.Text;

using Curl.Protocol.Abstractions;

namespace Curl.Core.Multipart;

/// <summary>
/// Pins BL-6184: a form file already open from before the run's trace file opened, as a named pipe is, is read and
/// closed by its part instead of being opened again.
/// </summary>
[TestClass]
public sealed class MultipartFormBodyBuilderOpenedBeforeTraceTests
{
    private static readonly MultipartFormPart[] NoParts = [];

    private static readonly MultipartFormPart[] OnePart =
        [new MultipartFormPart("f", MultipartFormPartKind.FileUpload, "pipe", null, null, [], NoParts)];

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task BuildAsync_FileOpenedBeforeTrace_SendsThatOpenAndClosesIt(bool mailMessage)
    {
        MemoryStream kept = new(Encoding.UTF8.GetBytes("from the writer"));

        string body = await BuildAndReadAsync(
            new FormFileSystem(), _ => FileOpenResult.Opened(kept, kept.Length, null), mailMessage);

        Assert.Contains("from the writer", body);
        Assert.IsFalse(kept.CanRead);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task BuildAsync_NoOpenKeptForTheFile_OpensIt(bool mailMessage)
    {
        string body = await BuildAndReadAsync(new FormFileSystem().WithFile("pipe", "from the disk"), _ => null, mailMessage);

        Assert.Contains("from the disk", body);
    }

    private async Task<string> BuildAndReadAsync(
        FormFileSystem files,
        Func<string, FileOpenResult?> takeFileOpenedBeforeTrace,
        bool mailMessage)
    {
        MultipartFormBodyBuilder builder = new(files, Encoding.UTF8, () => "B", standardInput: null);

        MultipartFormBuildResult result = mailMessage
            ? await builder.BuildMailMessageAsync(
                OnePart, MultipartNameEscaping.Percent, [], TestContext.CancellationToken, null, takeFileOpenedBeforeTrace)
            : await builder.BuildAsync(
                OnePart, MultipartNameEscaping.Percent, null, TestContext.CancellationToken, null, takeFileOpenedBeforeTrace);

        using MemoryStream received = new();
        await using (result.Body!.Content)
        {
            await result.Body.Content.CopyToAsync(received, TestContext.CancellationToken);
        }

        return Encoding.UTF8.GetString(received.ToArray());
    }
}
