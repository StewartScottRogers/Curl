namespace Curl.Extension.Abstractions.Transfer;

/// <summary>Checks that the headers extension hooks add are counted apart from <c>-H</c>'s (ADR-1556, EXT-162).</summary>
[TestClass]
public sealed class ExtensionHeaderCountTests
{
    [TestMethod]
    public void WithRequestHeaders_HeadersAddedTwice_CountsBothAdditionsButNotTheHeadersGivenWithH()
    {
        TransferContext own = new() { Url = CurlUrl.Parse("s3://bkt/k"), Output = new MemoryStream(), Http = new HttpRequestOptions { Headers = ["X-Curl: own"] } };

        ITransferContext given = own.WithRequestHeaders(["traceparent: 00-a-b-01"]).WithRequestHeaders(["DPoP: x", "Y: z"]);

        Assert.AreEqual(3, given.Http!.ExtensionHeaderCount);
        Assert.AreEqual(0, own.Http.ExtensionHeaderCount);
    }

    [TestMethod]
    public async Task ExecuteAsync_HookAddingRequestHeaders_LeavesTheHandlerOnlyTheHeadersGivenWithHUncounted()
    {
        CountingHandler handler = new();
        TransferContext own = new() { Url = CurlUrl.Parse("s3://bkt/k"), Output = new MemoryStream(), Http = new HttpRequestOptions { Headers = ["X-Curl: own"] } };

        await new TransferHooks([new AddingHook()]).Around(handler).ExecuteAsync(own);

        Assert.AreEqual(2, handler.Headers);
        Assert.AreEqual(1, handler.ExtensionHeaders);
    }

    private sealed class AddingHook : ITransferHook
    {
        public IEnumerable<string> RequestHeadersFor(ITransferContext context) => ["X-Hook: added"];
    }

    private sealed class CountingHandler : IProtocolHandler
    {
        public int Headers { get; private set; }

        public int ExtensionHeaders { get; private set; }

        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["s3"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            Headers = context.Http!.Headers.Count;
            ExtensionHeaders = context.Http.ExtensionHeaderCount;
            return ValueTask.FromResult(TransferResult.Success(0));
        }
    }
}
