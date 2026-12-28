using Curl.Protocol.Abstractions;

namespace Curl.Extension.Abstractions.Transfer;

/// <summary>Pins how a handler finds its own hook's context inside the wrappers put around it (BL-7511, ADR-2004).</summary>
[TestClass]
public sealed class TransferContextSearchTests
{
    [TestMethod]
    public void FindContext_ItselfOrInsideWrappers_GivesIt()
    {
        TransferContext context = Context();
        ITransferContext wrapped = context.WithUpload(new MemoryStream()).WithUpload(new MemoryStream());

        Assert.AreSame(context, context.FindContext<TransferContext>());
        Assert.AreSame(context, wrapped.FindContext<TransferContext>());
    }

    [TestMethod]
    public void FindContext_NoneOfTheType_GivesNull() =>
        Assert.IsNull(Context().WithUpload(new MemoryStream()).FindContext<HookedTransferContext>());

    [TestMethod]
    public void WithUpload_ReplacesTheUploadAndKeepsTheRest()
    {
        MemoryStream upload = new();
        TransferContext context = Context();

        ITransferContext changed = context.WithUpload(upload);

        Assert.AreSame(upload, changed.Upload);
        Assert.AreSame(context.Url, changed.Url);
        Assert.AreSame(context.Credentials, changed.Credentials);
        Assert.AreEqual((true, true, 1), (changed.UploadSizeIsDeclared, changed.UserNameGivenEmpty, changed.PostData!.Value.Length));
    }

    private static TransferContext Context() => new()
    {
        Url = CurlUrl.Parse("s3://h/p"),
        Output = new MemoryStream(),
        PostData = new byte[] { 1 },
        Credentials = new System.Net.NetworkCredential("u", "p"),
        UploadSizeIsDeclared = true,
        UserNameGivenEmpty = true,
    };
}
