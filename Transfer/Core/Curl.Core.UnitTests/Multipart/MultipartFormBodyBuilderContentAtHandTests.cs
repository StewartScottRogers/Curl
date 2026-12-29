using System.Text;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Core.Multipart;

/// <summary>
/// Pins which form bodies <see cref="MultipartFormBodyBuilder" /> marks <see cref="StreamBody.IsContentAtHand" />, so that the
/// request head goes out in one write with them as curl 8.24.0 sends it (BL-7602): a body of fields and files is, one with a
/// standard input or callback part is not.
/// </summary>
[TestClass]
public sealed class MultipartFormBodyBuilderContentAtHandTests
{
    private static readonly string[] NoHeaders = [];

    private static readonly MultipartFormPart[] NoParts = [];

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(MultipartFormPartKind.Text, "v", true)]
    [DataRow(MultipartFormPartKind.FileUpload, "f.txt", true)]
    [DataRow(MultipartFormPartKind.FileUpload, MultipartFormPart.StandardInputPath, false)]
    public async Task BuildAsync_Part_SaysWhetherTheBodyIsAtHand(MultipartFormPartKind kind, string value, bool atHand)
    {
        using MemoryStream standardInput = new("in"u8.ToArray(), writable: false);
        MultipartFormBodyBuilder builder = new(new FormFileSystem().WithFile("f.txt", "file"), Encoding.UTF8, () => "B", standardInput);

        MultipartFormBuildResult result = await builder.BuildAsync(
            [new MultipartFormPart("f", kind, value, null, null, NoHeaders, NoParts)],
            TestContext.CancellationToken);

        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("part", $"{kind}:{value}");
        diagnostics.Act("isBuilt", result.IsBuilt);
        Assert.AreEqual(atHand, result.Body!.IsContentAtHand);
    }

    [TestMethod]
    [DataRow("f.txt", true)]
    [DataRow(MultipartFormPart.StandardInputPath, false)]
    public async Task BuildAsync_EncodedSubparts_SayWhetherTheBodyIsAtHand(string path, bool atHand)
    {
        using MemoryStream standardInput = new("in"u8.ToArray(), writable: false);
        MultipartFormBodyBuilder builder = new(new FormFileSystem().WithFile("f.txt", "file"), Encoding.UTF8, () => "B", standardInput);
        MultipartFormPart file = new("f", MultipartFormPartKind.FileUpload, path, null, null, NoHeaders, NoParts);
        MultipartFormPart mixed = new("m", MultipartFormPartKind.Multipart, string.Empty, null, null, NoHeaders, [file]) { Encoder = "base64" };

        MultipartFormBuildResult result = await builder.BuildAsync([mixed], TestContext.CancellationToken);

        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("sub-part", path);
        diagnostics.Act("isBuilt", result.IsBuilt);
        Assert.AreEqual(atHand, result.Body!.IsContentAtHand);
    }
}
