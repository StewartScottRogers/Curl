using System.Net;
using System.Text;
using Curl.Protocol.Abstractions;
using static Curl.Extension.ResumableUpload.Transfer.ScriptedNext;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extension.ResumableUpload.Transfer;

/// <summary>
/// Pins the resumable upload flows over a scripted rest of curl's transfer: tus 1.0 ("Creation", "Core Protocol") and
/// draft-ietf-httpbis-resumable-upload (upload creation, upload append, offset retrieval), with resumption after a
/// broken connection, the last response as the transfer's, and every request sent through <c>next</c> so
/// <c>-v</c>, <c>--trace</c>, <c>--har</c> and <c>--record</c> see it (EXT-119, ADR-1379).
/// </summary>
[TestClass]
public sealed class ResumableUploadTransferHookTests
{
    private static readonly HttpRequestOptions Following = new() { FollowRedirects = true };
    private static readonly Answer TusOptions = Response(204, "", "Tus-Resumable: 1.0.0", "Tus-Version: 1.0.0,0.2.2", "Tus-Extension: creation,expiration");
    private static readonly Answer TusCreated = Response(201, "", "Location: /files/24e5", "Tus-Resumable: 1.0.0");
    private static readonly Answer TusPatched = Response(204, "", "Tus-Resumable: 1.0.0", "Upload-Offset: 5");
    private static readonly Answer IetfOptions = Response(200, "", "Allow: GET, PUT", "Upload-Limit: min-size=0");
    private static readonly Answer IetfCreated = Response(201, "", "Location: /uploads/7");
    private static readonly Answer IetfAppended = Response(200, "done", "Content-Length: 4");

    [TestMethod]
    public async Task ExecuteAsync_WithoutUploadOrOverAnotherScheme_CallsNextUnchanged()
    {
        var plain = new TransferContext { Url = CurlUrl.Parse("http://up.example.com/files"), Output = new MemoryStream() };
        var ftp = Context("ftp://up.example.com/files");
        var expected = TransferResult.Success(42);
        List<ITransferContext> given = [];

        foreach (var context in new ITransferContext[] { plain, ftp })
        {
            Assert.AreSame(expected, await new ResumableUploadTransferHook().ExecuteAsync(context, sent => { given.Add(sent); return ValueTask.FromResult(expected); }));
        }

        CollectionAssert.AreEqual(new ITransferContext[] { plain, ftp }, given);
    }

    [TestMethod]
    public void Constructor_NegativeResumptions_Throws()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ResumableUploadTransferHook(-1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ResumableUploadTransferHook(memoryLimit: -1));
        Assert.AreEqual(ResumableUploadTransferHook.DefaultMaxResumptions, new ResumableUploadTransferHook().MaxResumptions);
    }

    [TestMethod]
    public async Task ExecuteAsync_TusServer_SendsOptionsPostAndPatchThroughNext()
    {
        // EXT-119: each request goes through the rest of curl's transfer, so --har, --record, -v and --trace see all three.
        var next = new ScriptedNext(TusOptions, TusCreated, TusPatched);
        var context = Context("http://up.example.com/files?x=1", http: new HttpRequestOptions { Fail = HttpFailMode.Fail });

        var result = await new ResumableUploadTransferHook().ExecuteAsync(context, next.SendAsync);

        Assert.AreEqual(
            "OPTIONS http://up.example.com/files?x=1 [] -|POST http://up.example.com/files?x=1 [Tus-Resumable: 1.0.0,Upload-Length: 5,Content-Length: 0] -|"
            + "PATCH http://up.example.com/files/24e5 [Tus-Resumable: 1.0.0,Upload-Offset: 0,Content-Type: application/offset+octet-stream] hello",
            Describe(next));
        Assert.IsTrue(next.Sent.All(sent => sent.Context.Http!.Fail == HttpFailMode.None && sent.Context.HeaderOutput is not null && sent.Context.DumpHeaderOutput is null));
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(204, result.Report!.ResponseCode);
        Assert.AreEqual("PATCH", result.Report.Method);
        Assert.AreEqual(5, result.Report.UploadSize);
    }

    [TestMethod]
    [DataRow(CurlExitCode.RecvError, "3", "lo")]
    [DataRow(CurlExitCode.SendError, "5", "")]
    [DataRow(CurlExitCode.GotNothing, "0", "hello")]
    [DataRow(CurlExitCode.Http2Stream, "2", "llo")]
    [DataRow(CurlExitCode.Http2, "1", "ello")]
    [DataRow(CurlExitCode.PartialFile, "4", "o")]
    [DataRow(CurlExitCode.Http3, "2", "llo")]
    public async Task ExecuteAsync_TusPatchBroken_RetrievesTheOffsetWithHeadAndPatchesFromIt(CurlExitCode broken, string offset, string rest)
    {
        // tus 1.0 "Core Protocol": after a broken PATCH the client sends HEAD and resumes from its Upload-Offset, the
        // upload's whole length included.
        var next = new ScriptedNext(TusOptions, TusCreated, Failure(broken), Response(200, "", "Upload-Offset: " + offset, "Tus-Resumable: 1.0.0"), TusPatched);

        var result = await new ResumableUploadTransferHook().ExecuteAsync(Context("http://up.example.com/files"), next.SendAsync);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsTrue(next.Sent[3].Context.NoBody);
        Assert.AreEqual(
            $"HEAD http://up.example.com/files/24e5 [Tus-Resumable: 1.0.0] -|PATCH http://up.example.com/files/24e5 [Tus-Resumable: 1.0.0,Upload-Offset: {offset},Content-Type: application/offset+octet-stream] {rest}",
            Describe(next, skip: 3));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ExecuteAsync_AppendAnswers409_RetrievesTheOffsetAgainAndAppendsFromIt(bool tus)
    {
        // EXT-233: tus 1.0 "PATCH" and the draft's "Upload Append" answer a mismatched offset with 409; the server may
        // have stored more of a broken append since its offset was retrieved.
        var next = new ScriptedNext(
            tus ? TusOptions : IetfOptions, tus ? TusCreated : IetfCreated, Failure(CurlExitCode.RecvError),
            Response(204, "", "Upload-Offset: 2"), Response(409), Response(204, "", "Upload-Offset: 3"), tus ? TusPatched : IetfAppended);

        var result = await new ResumableUploadTransferHook().ExecuteAsync(Context("http://up.example.com/files"), next.SendAsync);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("HEAD", next.Sent[5].Method);
        Assert.AreEqual("lo", next.Sent[6].Upload);
    }

    [TestMethod]
    public async Task ExecuteAsync_Append409WithNoResumptionLeft_EndsWithHttpReturnedErrorAndSaysTheUploadIsIncomplete()
    {
        var next = new ScriptedNext(TusOptions, TusCreated, Response(409, "mismatch"));
        var context = Context("http://up.example.com/files");

        var result = await new ResumableUploadTransferHook(maxResumptions: 0).ExecuteAsync(context, next.SendAsync);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("The upload is incomplete: the server answered PATCH with 409.", result.ErrorMessage);
        Assert.AreEqual(409, result.Report!.ResponseCode);
        Assert.AreEqual("mismatch", Encoding.ASCII.GetString(((MemoryStream)context.Output).ToArray()));
    }

    [TestMethod]
    [DataRow(false, 500, "PATCH")]
    [DataRow(true, 404, "HEAD")]
    [DataRow(false, 307, "PATCH")]
    public async Task ExecuteAsync_AppendOrOffsetRetrievalRefused_NeverExitsZero(bool broken, int status, string method)
    {
        // EXT-233, ADR-1685: an upload resource exists and does not hold the whole upload.
        Answer[] script = broken
            ? [IetfOptions, IetfCreated, Failure(CurlExitCode.RecvError), Response(status)]
            : [IetfOptions, IetfCreated, Response(status)];
        var next = new ScriptedNext(script);

        var result = await new ResumableUploadTransferHook().ExecuteAsync(Context("http://up.example.com/files"), next.SendAsync);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual($"The upload is incomplete: the server answered {method} with {status}.", result.ErrorMessage);
        Assert.HasCount(script.Length, next.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_IetfServer_CreatesWithUploadCompleteFalseAndWritesTheLastResponse()
    {
        // draft-ietf-httpbis-resumable-upload "Upload Creation" and "Upload Append"; -H lines follow the flow's fields,
        // except one naming a flow field or Content-Length.
        var next = new ScriptedNext(IetfOptions, IetfCreated, IetfAppended);
        var headerOutput = new MemoryStream();
        var dumpHeaderOutput = new MemoryStream();
        var context = Context(
            "http://up.example.com/files",
            http: new HttpRequestOptions { Headers = ["Authorization: Bearer t", "upload-offset: 9", "Content-Length: 9", "NoColon"] },
            headerOutput: headerOutput,
            dumpHeaderOutput: dumpHeaderOutput);

        var result = await new ResumableUploadTransferHook().ExecuteAsync(context, next.SendAsync);

        Assert.AreEqual(
            "OPTIONS http://up.example.com/files [Authorization: Bearer t,upload-offset: 9,NoColon] -|"
            + "PUT http://up.example.com/files [Upload-Draft-Interop-Version: 6,Upload-Complete: ?0,Upload-Length: 5,Content-Length: 0,Authorization: Bearer t,upload-offset: 9,NoColon] -|"
            + "PATCH http://up.example.com/uploads/7 [Upload-Draft-Interop-Version: 6,Upload-Complete: ?1,Upload-Offset: 0,Content-Type: application/partial-upload,Authorization: Bearer t,NoColon] hello",
            Describe(next));
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("done", Encoding.ASCII.GetString(((MemoryStream)context.Output).ToArray()));
        Assert.AreEqual("HTTP/1.1 200 R\r\nContent-Length: 4\r\n\r\n", Encoding.ASCII.GetString(headerOutput.ToArray()));
        CollectionAssert.AreEqual(headerOutput.ToArray(), dumpHeaderOutput.ToArray());
        Assert.AreEqual(headerOutput.Length, result.Report!.HeaderSize);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ExecuteAsync_Creation_HasNoBodyForMultiPassAuthenticationToProbeAndSendAgain(bool tus)
    {
        // EXT-129: curl's handler sends a request with a body as an empty --digest or --ntlm probe and again after a 2xx,
        // which would create a second upload resource. A request with no body, chunked by -H included, is sent once.
        var next = new ScriptedNext(tus ? TusOptions : IetfOptions, tus ? TusCreated : IetfCreated, tus ? TusPatched : IetfAppended);
        var http = new HttpRequestOptions { AuthSchemes = HttpAuthSchemes.Digest, Headers = ["transfer-encoding: chunked"] };

        await new ResumableUploadTransferHook().ExecuteAsync(Context("http://up.example.com/files", http: http), next.SendAsync);

        var creation = next.Sent[1];
        Assert.IsNull(creation.Context.Upload);
        Assert.IsNull(creation.Context.PostData);
        Assert.AreEqual("Content-Length: 0", creation.Headers[^1]);
        CollectionAssert.Contains(next.Sent[2].Headers.ToArray(), "transfer-encoding: chunked");
    }

    [TestMethod]
    public async Task ExecuteAsync_IetfAppend_GivesItsEmptyAuthenticationProbeUploadCompleteFalse()
    {
        // ADR-1440: curl's handler may send an append's header fields first with no content for --digest or --ntlm, and a
        // server that asks for no authentication would complete an upload whose probe said Upload-Complete: ?1.
        var next = new ScriptedNext(IetfOptions, IetfCreated, IetfAppended);
        var http = new HttpRequestOptions { AuthSchemes = HttpAuthSchemes.Digest, Headers = ["X-A: 1", "upload-complete: ?1"] };

        await new ResumableUploadTransferHook().ExecuteAsync(Context("http://up.example.com/files", http: http), next.SendAsync);

        var append = next.Sent[2];
        Assert.AreEqual(
            "Upload-Draft-Interop-Version: 6,Upload-Complete: ?1,Upload-Offset: 0,Content-Type: application/partial-upload,X-A: 1",
            string.Join(',', append.Headers));
        Assert.AreEqual(
            "Upload-Draft-Interop-Version: 6,Upload-Complete: ?0,Upload-Offset: 0,Content-Type: application/partial-upload,X-A: 1",
            string.Join(',', append.Context.Http!.AuthProbeHeaders!));
        Assert.AreEqual("hello", append.Upload);
        Assert.IsNull(next.Sent[0].Context.Http!.AuthProbeHeaders);
        Assert.IsNull(next.Sent[1].Context.Http!.AuthProbeHeaders);
    }

    [TestMethod]
    public async Task ExecuteAsync_TusAppend_GivesItsEmptyAuthenticationProbeTheAppendsOwnFields()
    {
        var next = new ScriptedNext(TusOptions, TusCreated, TusPatched);

        await new ResumableUploadTransferHook().ExecuteAsync(Context("http://up.example.com/files"), next.SendAsync);

        CollectionAssert.AreEqual(next.Sent[2].Headers.ToArray(), next.Sent[2].Context.Http!.AuthProbeHeaders!.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_OptionsWithoutTusCreation_UsesTheIetfDraftWithCurlsMethod()
    {
        var next = new ScriptedNext(Response(204, "", "Tus-Version: 1.0.0", "Tus-Extension: termination", "Upload-Limit: min-size=0"), IetfCreated, IetfAppended);

        await new ResumableUploadTransferHook().ExecuteAsync(Context("http://up.example.com/files", http: new HttpRequestOptions { CustomMethod = "POST" }), next.SendAsync);

        Assert.AreEqual("POST", next.Sent[1].Method);
    }

    [TestMethod]
    [DataRow(200, "Allow: GET, PUT")]
    [DataRow(200, "Upload-Limit: not a dictionary!")]
    [DataRow(405, "Upload-Limit: min-size=0")]
    public async Task ExecuteAsync_OptionsShowNoResumableUploadSupport_UploadsLikeCurlsHandlerAndSendsNoCreationThatCouldEmptyTheResource(int status, string header)
    {
        // EXT-215: the draft's creation has no body, so a plain PUT server would empty the existing resource and store nothing.
        var next = new ScriptedNext(Response(status, "", header), Response(201, "stored"));
        var context = Context("http://up.example.com/keep.txt", headerOutput: new MemoryStream());

        var result = await new ResumableUploadTransferHook().ExecuteAsync(context, next.SendAsync);

        Assert.HasCount(2, next.Sent);
        Assert.AreEqual("OPTIONS", next.Sent[0].Method);
        Assert.AreSame(context, next.Sent[1].Context);
        Assert.AreEqual("hello", next.Sent[1].Upload);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_LocationOnAnotherOrigin_DropsCredentialsButKeepsOtherFields()
    {
        // Curl drops Authorization, Cookie and Proxy-Authorization on a cross-origin redirect, and so does the upload.
        var next = new ScriptedNext(IetfOptions, Response(201, "", "Location: https://store.example.net/u/1"), IetfAppended);
        var http = new HttpRequestOptions { Headers = ["Authorization: Bearer t", "cookie: a=b", "Proxy-Authorization: Basic x", "X-Trace: 1"], BearerToken = "t", UserAgent = "agent" };
        var credentials = new NetworkCredential("user", "secret");

        await new ResumableUploadTransferHook().ExecuteAsync(Context("http://up.example.com/files", http: http, credentials: credentials), next.SendAsync);

        var creation = next.Sent[1].Context;
        var append = next.Sent[2].Context;
        Assert.AreSame(credentials, creation.Credentials);
        Assert.AreEqual("t", creation.Http!.BearerToken);
        Assert.IsTrue(creation.Http.SendsCookieStrings);
        Assert.IsNull(append.Credentials);
        Assert.IsNull(append.Http!.BearerToken);
        Assert.IsFalse(append.Http.SendsCookieStrings);
        Assert.AreEqual("agent", append.Http.UserAgent);
        Assert.AreEqual("https://store.example.net/u/1", next.Sent[2].Url);
        CollectionAssert.AreEqual(new[] { "X-Trace: 1" }, append.Http.Headers.Skip(4).ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_UnseekableOrPartlyReadUpload_IsSentFromWhereItStands()
    {
        var unseekable = new UnseekableUpload(Encoding.ASCII.GetBytes("hello"));
        var partlyRead = new MemoryStream(Encoding.ASCII.GetBytes("xxhello")) { Position = 2 };

        foreach (var upload in new Stream[] { unseekable, partlyRead })
        {
            var next = new ScriptedNext(IetfOptions, IetfCreated, IetfAppended);
            await new ResumableUploadTransferHook().ExecuteAsync(Context("http://up.example.com/files", upload: upload), next.SendAsync);
            Assert.AreEqual("hello", next.Sent[2].Upload);
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_UnseekableUploadTooLargeForTheBuffer_IsSpooledResumedFromTheOffsetAndTheSpoolDisposed()
    {
        // BL-5967, ADR-1401: past the memory limit the upload goes to a spool file, so no length is too long for it.
        var spool = new MemoryStream();
        var next = new ScriptedNext(IetfOptions, IetfCreated, Failure(CurlExitCode.RecvError), Response(204, "", "Upload-Offset: 2"), IetfAppended);
        var upload = new UnseekableUpload(Encoding.ASCII.GetBytes("hello"));

        var result = await new ResumableUploadTransferHook(memoryLimit: 4, createSpoolFile: () => spool)
            .ExecuteAsync(Context("http://up.example.com/files", upload: upload), next.SendAsync);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("hello", next.Sent[2].Upload);
        Assert.AreEqual("llo", next.Sent[4].Upload);
        Assert.AreEqual(5, result.Report!.UploadSize);
        Assert.IsFalse(spool.CanRead);
    }

    [TestMethod]
    public async Task ExecuteAsync_UnseekableUploadPastTheBufferWithoutASpoolFactory_IsUploadedThroughATemporaryFile()
    {
        var next = new ScriptedNext(IetfOptions, IetfCreated, IetfAppended);
        var upload = new UnseekableUpload(Encoding.ASCII.GetBytes("hello"));

        var result = await new ResumableUploadTransferHook(memoryLimit: 0)
            .ExecuteAsync(Context("http://up.example.com/files", upload: upload), next.SendAsync);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("hello", next.Sent[2].Upload);
    }

    [TestMethod]
    public async Task ExecuteAsync_SpoolFileThatCannotBeCreated_EndsWithWriteErrorAfterOnlyTheOptions()
    {
        var next = new ScriptedNext(IetfOptions);
        var upload = new UnseekableUpload(Encoding.ASCII.GetBytes("hello"));

        var result = await new ResumableUploadTransferHook(memoryLimit: 0, createSpoolFile: () => throw new IOException("disk full"))
            .ExecuteAsync(Context("http://up.example.com/files", upload: upload), next.SendAsync);

        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode);
        Assert.AreEqual("Failed writing the upload to a temporary file: disk full", result.ErrorMessage);
        Assert.HasCount(1, next.Sent);
    }

    [TestMethod]
    [DataRow(CurlExitCode.GotNothing)]
    [DataRow(CurlExitCode.RecvError)]
    public async Task ExecuteAsync_OptionsConnectionBroken_UploadsLikeCurlsHandler(CurlExitCode broken)
    {
        // EXT-260, ADR-1658: a server that drops OPTIONS shows no resumable upload support.
        var next = new ScriptedNext(Failure(broken), Response(201, "stored"));
        var context = Context("http://up.example.com/keep.txt", headerOutput: new MemoryStream());

        var result = await new ResumableUploadTransferHook().ExecuteAsync(context, next.SendAsync);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.HasCount(2, next.Sent);
        Assert.AreSame(context, next.Sent[1].Context);
        Assert.AreEqual("hello", next.Sent[1].Upload);
    }

    [TestMethod]
    public async Task ExecuteAsync_FailureThatCannotResume_EndsWithItsExitCodeAndSendsNoMore()
    {
        var next = new ScriptedNext(Failure(CurlExitCode.CouldntConnect, "Failed to connect"));

        var result = await new ResumableUploadTransferHook().ExecuteAsync(Context("http://up.example.com/files"), next.SendAsync);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("Failed to connect", result.ErrorMessage);
        Assert.HasCount(1, next.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_BrokenWithNoResumptionLeft_EndsWithTheBreaksExitCode()
    {
        var next = new ScriptedNext(IetfOptions, IetfCreated, Failure(CurlExitCode.RecvError, message: null));

        var result = await new ResumableUploadTransferHook(maxResumptions: 0).ExecuteAsync(Context("http://up.example.com/files"), next.SendAsync);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(string.Empty, result.ErrorMessage);
    }

    [TestMethod]
    [DataRow("Upload-Offset: 9")]
    [DataRow("X-Other: 1")]
    public async Task ExecuteAsync_OffsetRetrievalWithoutAnOffsetInTheUpload_EndsWithWeirdServerReply(string field)
    {
        var next = new ScriptedNext(IetfOptions, IetfCreated, Failure(CurlExitCode.RecvError), Response(204, "", field));

        var result = await new ResumableUploadTransferHook().ExecuteAsync(Context("http://up.example.com/files"), next.SendAsync);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_OffsetRetrievalAnswers404WithFail_EndsWithHttpReturnedErrorAndWritesNothing()
    {
        var next = new ScriptedNext(IetfOptions, IetfCreated, Failure(CurlExitCode.RecvError), Response(404, "gone"));
        var context = Context("http://up.example.com/files", http: new HttpRequestOptions { Fail = HttpFailMode.Fail }, headerOutput: new MemoryStream());

        var result = await new ResumableUploadTransferHook().ExecuteAsync(context, next.SendAsync);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual(0, context.Output.Length);
        Assert.AreEqual(0, context.HeaderOutput!.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_CreationRefusedWithFailWithBody_WritesTheBodyAndEndsWithHttpReturnedError()
    {
        var next = new ScriptedNext(IetfOptions, Response(403, "no"));
        var context = Context("http://up.example.com/files", http: new HttpRequestOptions { Fail = HttpFailMode.FailWithBody });

        var result = await new ResumableUploadTransferHook().ExecuteAsync(context, next.SendAsync);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("no", Encoding.ASCII.GetString(((MemoryStream)context.Output).ToArray()));
        Assert.HasCount(2, next.Sent);
    }

    [TestMethod]
    [DataRow(403, HttpFailMode.None)]
    [DataRow(413, HttpFailMode.None)]
    [DataRow(500, HttpFailMode.None)]
    [DataRow(403, HttpFailMode.Fail)]
    [DataRow(413, HttpFailMode.Fail)]
    [DataRow(500, HttpFailMode.Fail)]
    [DataRow(403, HttpFailMode.FailWithBody)]
    [DataRow(413, HttpFailMode.FailWithBody)]
    [DataRow(500, HttpFailMode.FailWithBody)]
    public async Task ExecuteAsync_CreationRefused_EndsWithHttpReturnedErrorWithAndWithoutFail(int status, HttpFailMode fail)
    {
        // BL-7077, ADR-1743: nothing was uploaded.
        var next = new ScriptedNext(IetfOptions, Response(status, "no"));
        var context = Context("http://up.example.com/files", http: new HttpRequestOptions { Fail = fail });

        var result = await new ResumableUploadTransferHook().ExecuteAsync(context, next.SendAsync);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual(
            fail == HttpFailMode.None ? $"The upload is incomplete: the server answered PUT with {status}." : $"The requested URL returned error: {status}",
            result.ErrorMessage);
        Assert.AreEqual(fail == HttpFailMode.Fail ? string.Empty : "no", Encoding.ASCII.GetString(((MemoryStream)context.Output).ToArray()));
        Assert.AreEqual(0, result.Report!.UploadSize); // EXT-260: no upload byte was sent.
        Assert.HasCount(2, next.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_FollowedRedirectOfOptions_GivesTheFollowerTheRedirectWithoutReadingTheUpload()
    {
        // EXT-131, ADR-1480: curl's follower follows it, and the upload starts over at the target.
        var next = new ScriptedNext(Response(307, "", "Location: /tus"));
        var upload = new MemoryStream(Encoding.ASCII.GetBytes("hello"));
        var headers = new MemoryStream();
        var dumped = new MemoryStream();
        var context = Context("http://up.example.com/r307", upload, Following, headers, dumped);

        var result = await new ResumableUploadTransferHook().ExecuteAsync(context, next.SendAsync);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(307, result.Report!.ResponseCode);
        Assert.AreEqual("http://up.example.com/tus", result.Report.RedirectUrl);
        Assert.AreEqual(0, upload.Position);
        Assert.AreEqual("HTTP/1.1 307 R\r\nLocation: /tus\r\n\r\n", Encoding.ASCII.GetString(headers.ToArray()));
        CollectionAssert.AreEqual(headers.ToArray(), dumped.ToArray());
        Assert.HasCount(1, next.Sent);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ExecuteAsync_FollowedRedirectOfTheCreation_GivesTheFollowerTheRedirect(bool rewinder)
    {
        var next = new ScriptedNext(TusOptions, Response(307, "", "Location: /tus2"));
        Stream upload = rewinder ? new RewindableUpload("hello"u8.ToArray()) : new MemoryStream("hello"u8.ToArray());

        var result = await new ResumableUploadTransferHook().ExecuteAsync(Context("http://up.example.com/files", upload, Following), next.SendAsync);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("http://up.example.com/tus2", result.Report!.RedirectUrl);
        Assert.HasCount(2, next.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_FollowedRedirectOfTheCreationWithAnUploadThatCannotRewind_EndsWithSendFailRewind()
    {
        var next = new ScriptedNext(TusOptions, Response(307, "", "Location: /tus2"));
        var context = Context("http://up.example.com/files", new UnseekableUpload("hello"u8.ToArray()), Following);

        var result = await new ResumableUploadTransferHook().ExecuteAsync(context, next.SendAsync);

        Assert.AreEqual(CurlExitCode.SendFailRewind, result.ExitCode);
        Assert.Contains("redirected with 307", result.ErrorMessage!);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    public async Task ExecuteAsync_RedirectThatCannotCarryTheUpload_FailsSayingItWasRedirected(int stage)
    {
        // A 303 of OPTIONS (followed without a body), and a redirect of the append or of the offset retrieval.
        Answer[] script = stage switch
        {
            0 => [Response(303, "", "Location: /other")],
            1 => [TusOptions, TusCreated, Response(307, "", "Location: /other")],
            _ => [TusOptions, TusCreated, Failure(CurlExitCode.RecvError), Response(308, "", "Location: /other")],
        };
        var next = new ScriptedNext(script);

        var result = await new ResumableUploadTransferHook().ExecuteAsync(Context("http://up.example.com/files", http: Following), next.SendAsync);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.StartsWith("The upload was redirected: ", result.ErrorMessage!);
        Assert.HasCount(script.Length, next.Sent);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ExecuteAsync_RedirectNotToFollow_IsTheCreationsAnswer(bool following)
    {
        // Without -L any 3xx, and with -L one naming no target, is a refused creation (ADR-1743).
        Answer redirect = following ? Response(307) : Response(307, "", "Location: /tus");
        var next = new ScriptedNext(IetfOptions, redirect);

        var result = await new ResumableUploadTransferHook().ExecuteAsync(
            Context("http://up.example.com/files", http: following ? Following : null), next.SendAsync);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual(307, result.Report!.ResponseCode);
        Assert.IsNull(result.Report.RedirectUrl);
        Assert.AreEqual(0, result.Report.UploadSize);
        Assert.HasCount(2, next.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResultsWithoutAReport_AreTakenAsNoStatusAndEndTheUpload()
    {
        // A creation that reports no response (status 0) is no success.
        var next = new ScriptedNext(IetfOptions, Response(0));

        var result = await new ResumableUploadTransferHook().ExecuteAsync(Context("http://up.example.com/files"), next.SendAsync);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual(0, result.Report!.ResponseCode);
        Assert.HasCount(2, next.Sent);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ExecuteAsync_CreationAnsweredWithoutLocation_FailsAndSendsNoBody(bool tus)
    {
        // EXT-045, ADR-1103: no upload resource, so no upload bytes are sent.
        var next = new ScriptedNext(tus ? TusOptions : IetfOptions, Response(200, "ok"));

        var result = await new ResumableUploadTransferHook().ExecuteAsync(Context("http://up.example.com/files"), next.SendAsync);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "did not create an upload resource");
        Assert.IsNull(result.Report);
        Assert.HasCount(2, next.Sent);
    }

    [TestMethod]
    public void RequestContext_OverridesTheRequestsMembersAndPassesTheRestThrough()
    {
        var inner = new TransferContext { Url = CurlUrl.Parse("http://up.example.com/"), Output = new MemoryStream(), ResumeFrom = 3, NoBody = false, PostWithoutData = true };
        var url = CurlUrl.Parse("http://up.example.com/files/1");
        var http = new HttpRequestOptions();
        var output = new MemoryStream();
        var head = new MemoryStream();

        ITransferContext request = new ResumableUploadRequestContext(inner, url, http, Stream.Null, noBody: true, output, head, credentials: null);

        Assert.AreSame(url, request.Url);
        Assert.AreSame(output, request.Output);
        Assert.AreSame(Stream.Null, request.Upload);
        Assert.IsNull(request.ResumeFrom);
        Assert.IsFalse(request.ResumeUploadFromUnknownOffset);
        Assert.IsNull(request.Range);
        Assert.IsNull(request.RangeText);
        Assert.IsTrue(request.NoBody);
        Assert.AreSame(head, request.HeaderOutput);
        Assert.IsNull(request.DumpHeaderOutput);
        Assert.IsNull(request.PostData);
        Assert.IsFalse(request.PostWithoutData);
        Assert.IsNull(request.Credentials);
        Assert.AreSame(http, request.Http);
        Assert.AreEqual(
            (inner.MaxFileSize, inner.TimeCondition, inner.RemoteTime, inner.TelnetOptions, inner.TftpBlockSize, inner.TftpNoOptions, inner.FtpDisableEpsv, inner.FtpSkipPasvIp),
            (request.MaxFileSize, request.TimeCondition, request.RemoteTime, request.TelnetOptions, request.TftpBlockSize, request.TftpNoOptions, request.FtpDisableEpsv, request.FtpSkipPasvIp));
        Assert.AreEqual(
            (inner.FtpFileMethod, inner.FtpCreateDirectories, inner.FtpAccount, inner.FtpAlternativeToUser, inner.FtpSendPret, inner.ListOnly, inner.UseAscii, inner.Append),
            (request.FtpFileMethod, request.FtpCreateDirectories, request.FtpAccount, request.FtpAlternativeToUser, request.FtpSendPret, request.ListOnly, request.UseAscii, request.Append));
        Assert.AreEqual(
            (inner.FtpPort, inner.FtpUseEprt, inner.FtpAcceptTimeout, inner.FtpServerResponseTimeout, inner.SslLevel, inner.FtpSslControlOnly, inner.FtpCommandChannelClearing, inner.QuoteCommands),
            (request.FtpPort, request.FtpUseEprt, request.FtpAcceptTimeout, request.FtpServerResponseTimeout, request.SslLevel, request.FtpSslControlOnly, request.FtpCommandChannelClearing, request.QuoteCommands));
        Assert.AreEqual(
            (inner.ConvertLineEndings, inner.CreateFileMode, inner.PathAsIs, inner.ConnectTimeout, inner.MaxTime, inner.OperationStarted, inner.Proxy, inner.NoProxy),
            (request.ConvertLineEndings, request.CreateFileMode, request.PathAsIs, request.ConnectTimeout, request.MaxTime, request.OperationStarted, request.Proxy, request.NoProxy));
        Assert.AreEqual(
            (inner.Mail, inner.Ssh, inner.TimeProvider, inner.Events, inner.Progress, inner.CancellationToken, inner.DiagnosticLog),
            (request.Mail, request.Ssh, request.TimeProvider, request.Events, request.Progress, request.CancellationToken, request.DiagnosticLog));
    }

    private static string Describe(ScriptedNext next, int skip = 0) =>
        string.Join('|', next.Sent.Skip(skip).Select(sent => $"{sent.Method} {sent.Url} [{string.Join(',', sent.Headers)}] {sent.Upload ?? "-"}"));

    private static TransferContext Context(
        string url, Stream? upload = null, HttpRequestOptions? http = null, Stream? headerOutput = null, Stream? dumpHeaderOutput = null, NetworkCredential? credentials = null) => new()
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            Upload = upload ?? new MemoryStream(Encoding.ASCII.GetBytes("hello")),
            Http = http,
            Credentials = credentials,
            HeaderOutput = headerOutput,
            DumpHeaderOutput = dumpHeaderOutput,
        };
}
