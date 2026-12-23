namespace Curl.Extension.Abstractions.Transfer;

[TestClass]
public sealed class TransferContextContentCodedBodyTapTests
{
    [TestMethod]
    public void WithContentCodedBodyTap_HttpTransfer_SetsTheTapAndKeepsTheRest()
    {
        MemoryStream output = new();
        MemoryStream tap = new();
        TransferContext own = new() { Url = CurlUrl.Parse("http://example.com/"), Output = output, Http = new HttpRequestOptions { Compressed = true, Headers = ["X-Curl: own"] } };

        ITransferContext given = own.WithContentCodedBodyTap(tap);

        Assert.AreSame(tap, given.Http!.ContentCodedBodyTap);
        Assert.IsTrue(given.Http.Compressed);
        CollectionAssert.AreEqual(new[] { "X-Curl: own" }, given.Http.Headers.ToArray());
        Assert.AreSame(output, given.Output);
        Assert.IsNull(own.Http.ContentCodedBodyTap);
    }

    [TestMethod]
    public void WithContentCodedBodyTap_TransferThatIsNotHttp_GivesTheContextItself()
    {
        TransferContext own = new() { Url = CurlUrl.Parse("ftp://example.com/"), Output = new MemoryStream() };

        Assert.AreSame(own, own.WithContentCodedBodyTap(new MemoryStream()));
    }

    [TestMethod]
    public void WithContentCodedBodyTap_NullArguments_Throw()
    {
        TransferContext own = new() { Url = CurlUrl.Parse("http://example.com/"), Output = new MemoryStream() };

        Assert.ThrowsExactly<ArgumentNullException>(() => TransferContextContentCodedBodyTap.WithContentCodedBodyTap(null!, new MemoryStream()));
        Assert.ThrowsExactly<ArgumentNullException>(() => own.WithContentCodedBodyTap(null!));
    }
}
