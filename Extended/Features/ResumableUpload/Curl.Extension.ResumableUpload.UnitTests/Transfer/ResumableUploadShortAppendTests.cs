using System.Text;
using Curl.Protocol.Abstractions;
using static Curl.Extension.ResumableUpload.Transfer.ScriptedNext;

namespace Curl.Extension.ResumableUpload.Transfer;

/// <summary>
/// Pins what a 2xx append that does not hold the whole upload does (EXT-240): the upload goes on from the
/// <c>Upload-Offset</c> the response states, and ends with exit 22 when the server's offset does not advance.
/// </summary>
[TestClass]
public sealed class ResumableUploadShortAppendTests
{
    private static readonly Answer TusOptions = Response(204, "", "Tus-Version: 1.0.0", "Tus-Extension: creation");
    private static readonly Answer IetfOptions = Response(200, "", "Upload-Limit: min-size=0");
    private static readonly Answer Created = Response(201, "", "Location: /uploads/7");

    [TestMethod]
    [DataRow(true, "Upload-Offset: 2")]
    [DataRow(false, "Upload-Offset: 2")]
    [DataRow(false, "Upload-Offset: 2", "Upload-Complete: ?0")]
    public async Task ExecuteAsync_AppendStatesASmallerOffset_AppendsTheRestFromIt(bool tus, params string[] fields)
    {
        var next = new ScriptedNext(tus ? TusOptions : IetfOptions, Created, Response(204, "", fields), Response(204, "", "Upload-Offset: 5"));

        var result = await UploadHelloAsync(next);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.HasCount(4, next.Sent);
        Assert.AreEqual("PATCH", next.Sent[3].Method);
        Assert.AreEqual("llo", next.Sent[3].Upload);
        CollectionAssert.Contains(next.Sent[3].Headers.ToArray(), "Upload-Offset: 2");
    }

    [TestMethod]
    [DataRow(true, "Upload-Offset: 0")]
    [DataRow(false, "Upload-Offset: 0")]
    [DataRow(false, "Upload-Complete: ?0")]
    [DataRow(false, "Upload-Complete: ?0", "Upload-Offset: 5")]
    public async Task ExecuteAsync_AppendLeavesTheUploadShortWithoutProgress_EndsWithHttpReturnedError(bool tus, params string[] fields)
    {
        var next = new ScriptedNext(tus ? TusOptions : IetfOptions, Created, Response(204, "", fields));

        var result = await UploadHelloAsync(next);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("The upload is incomplete: the server answered PATCH with 204.", result.ErrorMessage);
        Assert.HasCount(3, next.Sent);
    }

    [TestMethod]
    [DataRow("Upload-Complete: ?1")]
    [DataRow("Upload-Complete: nonsense")]
    public async Task ExecuteAsync_IetfAppendNotSayingTheUploadIsIncomplete_Succeeds(string field)
    {
        var next = new ScriptedNext(IetfOptions, Created, Response(200, "done", field));

        var result = await UploadHelloAsync(next);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.HasCount(3, next.Sent);
    }

    private static async Task<TransferResult> UploadHelloAsync(ScriptedNext next)
    {
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("http://up.example.com/files"),
            Output = new MemoryStream(),
            Upload = new MemoryStream(Encoding.ASCII.GetBytes("hello")),
        };
        return await new ResumableUploadTransferHook().ExecuteAsync(context, next.SendAsync);
    }
}
