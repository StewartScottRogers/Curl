using System.Text;
using Curl.Protocol.Abstractions;
using static Curl.Extension.ResumableUpload.Transfer.ScriptedNext;

namespace Curl.Extension.ResumableUpload.Transfer;

/// <summary>
/// Pins that no append of an IETF resumable upload is larger than the <c>max-append-size</c> the server's
/// <c>Upload-Limit</c> states (EXT-241, draft-ietf-httpbis-resumable-upload "Upload Limit").
/// </summary>
[TestClass]
public sealed class ResumableUploadAppendSizeTests
{
    private static readonly Answer Created = Response(201, "", "Location: /uploads/7");
    private static readonly Answer Part = Response(201, "", "Upload-Complete: ?0");

    [TestMethod]
    public async Task ExecuteAsync_OptionsStateAMaxAppendSize_AppendsInPiecesAndOnlyTheLastCompletes()
    {
        var next = new ScriptedNext(Limit(2), Created, Part, Part, Response(200, "done"));
        var context = Context();

        var result = await new ResumableUploadTransferHook().ExecuteAsync(context, next.SendAsync);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("he|ll|o", Appended(next));
        CollectionAssert.AreEqual(new[] { "?0", "?0", "?1" }, next.Sent.Skip(2).Select(sent => Field(sent, "Upload-Complete")).ToArray());
        CollectionAssert.AreEqual(new[] { "0", "2", "4" }, next.Sent.Skip(2).Select(sent => Field(sent, "Upload-Offset")).ToArray());
        Assert.AreEqual("done", Encoding.ASCII.GetString(((MemoryStream)context.Output).ToArray()));
    }

    [TestMethod]
    public async Task ExecuteAsync_CreationStatesASmallerMaxAppendSize_HoldsToIt()
    {
        var next = new ScriptedNext(Limit(4), Response(201, "", "Location: /uploads/7", "Upload-Limit: max-append-size=3"), Part, Response(200));

        await new ResumableUploadTransferHook().ExecuteAsync(Context(), next.SendAsync);

        Assert.AreEqual("hel|lo", Appended(next));
    }

    [TestMethod]
    public async Task ExecuteAsync_PieceBroken_GoesOnFromTheRetrievedOffsetWithinTheLimitItStates()
    {
        var next = new ScriptedNext(
            Limit(4), Created, Failure(CurlExitCode.RecvError), Response(204, "", "Upload-Offset: 1", "Upload-Limit: max-append-size=2"),
            Part, Response(200));

        var result = await new ResumableUploadTransferHook().ExecuteAsync(Context(), next.SendAsync);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("el", next.Sent[4].Upload);
        Assert.AreEqual("lo", next.Sent[5].Upload);
    }

    [TestMethod]
    public async Task ExecuteAsync_LastPieceTakenButNotCompleted_CompletesWithAnEmptyAppend()
    {
        var next = new ScriptedNext(Limit(2), Created, Part, Response(201, "", "Upload-Offset: 5"), Response(200));

        var result = await new ResumableUploadTransferHook().ExecuteAsync(Context(), next.SendAsync);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("he|ll|", Appended(next));
        Assert.AreEqual("?1", Field(next.Sent[4], "Upload-Complete"));
    }

    [TestMethod]
    [DataRow(0, "Upload-Complete: ?0")]
    [DataRow(2, "Upload-Offset: 0")]
    public async Task ExecuteAsync_PieceThatMovesNothing_EndsWithHttpReturnedError(int limit, string field)
    {
        var next = new ScriptedNext(Limit(limit), Created, Response(201, "", field));

        var result = await new ResumableUploadTransferHook().ExecuteAsync(Context(), next.SendAsync);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.HasCount(3, next.Sent);
    }

    private static Answer Limit(int size) => Response(200, "", $"Upload-Limit: max-append-size={size}");

    private static string Appended(ScriptedNext next) => string.Join('|', next.Sent.Skip(2).Select(sent => sent.Upload));

    private static string Field(SentRequest sent, string name) =>
        sent.Headers.Single(line => line.StartsWith(name + ": ", StringComparison.Ordinal))[(name.Length + 2)..];

    private static TransferContext Context() => new()
    {
        Url = CurlUrl.Parse("http://up.example.com/files"),
        Output = new MemoryStream(),
        Upload = new MemoryStream(Encoding.ASCII.GetBytes("hello")),
    };
}
