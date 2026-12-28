using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Core.Multipart;

/// <summary>
/// Pins STD-637 (BL-7500): when standard input is a file, a second <c>-F</c> part that reads it declares the file's size
/// like the first and fails when the send reaches its data; an empty file or a pipe gives an empty second part.
/// Measured with curl 8.24.0 on Windows and Linux.
/// </summary>
[TestClass]
public sealed class FitnessStd637Tests
{
    private const string First = "--B\r\nContent-Disposition: form-data; name=\"a\"\r\n\r\n";

    private const string Second = "\r\n--B\r\nContent-Disposition: form-data; name=\"b\"\r\n";

    private const string End = "\r\n--B--\r\n";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(null, "\r\n", 3, DisplayName = "no encoder")]
    [DataRow("base64", "Content-Transfer-Encoding: base64\r\n\r\n", 4, DisplayName = "base64 declares the encoded size")]
    public async Task BuildAsync_SecondPartReadsADrainedFile_DeclaresItsSizeAndFailsThere(string? encoder, string endOfHead, int declared)
    {
        MultipartFormBuildResult form = await BuildAsync("aaa", isFile: true, encoder);
        using MemoryStream sent = new();

        RequestBodyReadFailedException failed = await Assert.ThrowsExactlyAsync<RequestBodyReadFailedException>(
            () => form.Body!.Content.CopyToAsync(sent, TestContext.CancellationToken));

        string beforeData = First + "aaa" + Second + endOfHead;
        Assert.AreEqual(beforeData, Encoding.ASCII.GetString(sent.ToArray()));
        Assert.AreEqual(beforeData.Length + declared + End.Length, form.Body!.Length);
        Assert.AreEqual(CurlExitCode.ReadError, failed.ExitCode);
        Assert.AreEqual(MultipartFormBodyBuilder.ReadFailedMessage, failed.Message);
    }

    [TestMethod]
    [DataRow("aaa", false, DisplayName = "a pipe")]
    [DataRow("", true, DisplayName = "an empty file")]
    public async Task BuildAsync_SecondPartReadsAPipeOrAnEmptyFile_IsEmpty(string input, bool isFile)
    {
        MultipartFormBuildResult form = await BuildAsync(input, isFile, encoder: null);
        using MemoryStream sent = new();

        await form.Body!.Content.CopyToAsync(sent, TestContext.CancellationToken);

        Assert.AreEqual(First + input + Second + "\r\n" + End, Encoding.ASCII.GetString(sent.ToArray()));
        Assert.AreEqual(sent.Length, form.Body.Length);
    }

    private async Task<MultipartFormBuildResult> BuildAsync(string input, bool isFile, string? encoder)
    {
        using MemoryStream standardInput = new(Encoding.ASCII.GetBytes(input), writable: false);
        MultipartFormBodyBuilder builder = new(new FormFileSystem(), Encoding.UTF8, () => "B", standardInput) { StandardInputIsFile = () => isFile };
        return await builder.BuildAsync([Part("a", null), Part("b", encoder)], TestContext.CancellationToken);
    }

    private static MultipartFormPart Part(string name, string? encoder) =>
        new(name, MultipartFormPartKind.FileContent, MultipartFormPart.StandardInputPath, null, null, [], []) { Encoder = encoder };
}
