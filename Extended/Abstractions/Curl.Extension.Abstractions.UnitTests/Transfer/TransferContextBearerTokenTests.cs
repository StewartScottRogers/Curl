namespace Curl.Extension.Abstractions.Transfer;

[TestClass]
public sealed class TransferContextBearerTokenTests
{
    [TestMethod]
    public void WithBearerToken_TransferWithHttpOptions_SetsTheTokenAndKeepsTheRest()
    {
        MemoryStream output = new();
        TransferContext own = new() { Url = CurlUrl.Parse("az://acct/ctr/blob"), Output = output, Http = new HttpRequestOptions { Headers = ["X-Own: 1"], BearerToken = "old" } };

        ITransferContext given = own.WithBearerToken("new");

        Assert.AreEqual("new", given.Http!.BearerToken);
        CollectionAssert.AreEqual(new[] { "X-Own: 1" }, given.Http.Headers.ToArray());
        Assert.AreSame(output, given.Output);
        Assert.AreEqual("old", own.Http!.BearerToken);
    }

    [TestMethod]
    public void WithBearerToken_TransferWithoutHttpOptions_GivesOptionsHoldingTheToken()
    {
        TransferContext own = new() { Url = CurlUrl.Parse("gs://bkt/o"), Output = new MemoryStream() };

        Assert.AreEqual("tok", own.WithBearerToken("tok").Http!.BearerToken);
    }

    [TestMethod]
    public void WithBearerToken_WithoutAContextOrToken_Throws()
    {
        TransferContext own = new() { Url = CurlUrl.Parse("gs://bkt/o"), Output = new MemoryStream() };

        Assert.ThrowsExactly<ArgumentNullException>(() => TransferContextBearerToken.WithBearerToken(null!, "t"));
        Assert.ThrowsExactly<ArgumentNullException>(() => own.WithBearerToken(null!));
    }
}
