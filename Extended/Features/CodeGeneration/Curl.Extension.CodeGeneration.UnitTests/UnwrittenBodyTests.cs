namespace Curl.Extension.CodeGeneration.UnitTests;

// EXT-296 (BL-7188, ADR-1800): generated code never sends an upload without its body.
[TestClass]
public sealed class UnwrittenBodyTests
{
    private static readonly byte[] File = "file bytes"u8.ToArray();

    [TestMethod]
    public void From_ASeekableUpload_WritesItsBytesAndLeavesTheStreamWhereItWas()
    {
        var upload = new MemoryStream(File);

        var request = GeneratedRequest.From(Upload(upload));

        Assert.AreEqual("PUT", request.Method);
        CollectionAssert.AreEqual(File, request.Body);
        Assert.IsNull(request.Refusal);
        Assert.AreEqual(0, upload.Position);
    }

    [TestMethod]
    public void From_AnUploadThatCannotBeReadAhead_IsRefused()
    {
        var tooLarge = new MemoryStream(new byte[GeneratedRequest.MaxReadAheadBytes + 1]);

        Assert.AreEqual(GeneratedRequest.UnwrittenBodyRefusal, GeneratedRequest.From(Upload(new UnseekableStream())).Refusal);
        Assert.AreEqual(GeneratedRequest.UnwrittenBodyRefusal, GeneratedRequest.From(Upload(tooLarge)).Refusal);
    }

    [TestMethod]
    public void From_AFormThatCannotBeReadAhead_IsRefused()
    {
        var http = new HttpRequestOptions { Body = new StreamBody(new UnseekableStream(), null, "multipart/form-data") };

        var request = GeneratedRequest.From(new TransferContext { Url = CurlUrl.Parse("http://h/"), Output = Stream.Null, Http = http });

        Assert.IsNull(request.Body);
        Assert.AreEqual(GeneratedRequest.UnwrittenBodyRefusal, request.Refusal);
    }

    [TestMethod]
    public void From_AnUploadOfPartOfAFile_IsRefused()
    {
        TransferContext[] partial =
        [
            new() { Url = CurlUrl.Parse("http://h/f"), Output = Stream.Null, Upload = new MemoryStream(File), ResumeFrom = 4 },
            new() { Url = CurlUrl.Parse("http://h/f"), Output = Stream.Null, Upload = new MemoryStream(File), ResumeUploadFromUnknownOffset = true },
            new() { Url = CurlUrl.Parse("http://h/f"), Output = Stream.Null, Upload = new MemoryStream(File), Range = ByteRange.Bounded(0, 3) },
            new() { Url = CurlUrl.Parse("http://h/f"), Output = Stream.Null, Upload = new MemoryStream(File), RangeText = "0-3" },
        ];

        foreach (var context in partial)
        {
            Assert.AreEqual(GeneratedRequest.PartialUploadRefusal, GeneratedRequest.From(context).Refusal);
        }
    }

    [TestMethod]
    public void For_ARefusedRequestAfterOthers_SendsNothingAtAll()
    {
        GeneratedRequest[] requests =
        [
            GeneratedRequest.From(new TransferContext { Url = CurlUrl.Parse("http://h/a"), Output = Stream.Null }),
            GeneratedRequest.From(Upload(new UnseekableStream())),
        ];

        var program = CSharpProgram.For(requests);
        var script = PowerShellScript.For(requests);

        StringAssert.Contains(program, "throw new NotSupportedException(" + CSharpProgram.Literal(GeneratedRequest.UnwrittenBodyRefusal) + ");\n");
        Assert.DoesNotContain("SendAsync", program);
        StringAssert.Contains(script, "\nthrow " + PowerShellScript.Literal(GeneratedRequest.UnwrittenBodyRefusal) + "\n");
        Assert.DoesNotContain("Invoke-RestMethod -Uri", script);
    }

    [TestMethod]
    public void From_CookieStrings_AreSentUnlessHGaveACookie()
    {
        var given = new HttpRequestOptions { CookieStrings = "k=v", Headers = ["Cookie: mine=1"] };

        Assert.AreEqual("k=v", Request(new HttpRequestOptions { CookieStrings = "k=v" }).Headers.Single(header => header.Key == "Cookie").Value);
        Assert.AreEqual("mine=1", Request(given).Headers.Single(header => header.Key == "Cookie").Value);
    }

    [TestMethod]
    public void For_CookieFiles_SaysTheyAreLeftOut()
    {
        GeneratedRequest[] requests = [Request(new HttpRequestOptions { HasCookieFiles = true })];

        StringAssert.Contains(CSharpProgram.For(requests), "// Left out: " + GeneratedRequest.CookieFilesOmission + "\n");
        StringAssert.Contains(PowerShellScript.For(requests), "# Left out: " + GeneratedRequest.CookieFilesOmission + "\n");
    }

    private static GeneratedRequest Request(HttpRequestOptions http) =>
        GeneratedRequest.From(new TransferContext { Url = CurlUrl.Parse("http://h/"), Output = Stream.Null, Http = http });

    private static TransferContext Upload(Stream upload) => new() { Url = CurlUrl.Parse("http://h/f"), Output = Stream.Null, Upload = upload };

    private sealed class UnseekableStream : MemoryStream
    {
        public override bool CanSeek => false;
    }
}
