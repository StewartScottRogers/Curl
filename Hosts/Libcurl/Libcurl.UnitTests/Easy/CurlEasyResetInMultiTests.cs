using Libcurl.Easy;
using Libcurl.Mime;
using Libcurl.Options;
using Libcurl.UnitTests.Mime.Mime;

namespace Libcurl.UnitTests.Easy;

// curl 8.24.0's curl_easy_reset does nothing while the handle is added to a multi handle (BL-6825).
[TestClass]
public sealed class CurlEasyResetInMultiTests
{
    [TestMethod]
    public void Reset_HandleAddedToAMultiHandle_KeepsItsBoundMimePostAndItsOptions()
    {
        var transfer = new FakeEasyTransfer { IsAddedToMulti = true };
        using var easy = new CurlEasy(transfer, EasyOptionDispatch.Default);
        using var mime = new CurlMime(new FakeMimeBuilder());
        mime.AddPart().SetName("greeting");
        easy.SetOption(CurlOption.Mimepost, mime);

        easy.Reset();
        easy.Perform();

        Assert.AreEqual(0, transfer.ResetCount);
        Assert.AreEqual("greeting", transfer.PerformedWith!.Http.MimePost!.Parts.Single().Name);
    }

    [TestMethod]
    public void Reset_HandleNoLongerInAMultiHandle_ForgetsItsBoundMimePost()
    {
        var transfer = new FakeEasyTransfer { IsAddedToMulti = true };
        using var easy = new CurlEasy(transfer, EasyOptionDispatch.Default);
        using var mime = new CurlMime(new FakeMimeBuilder());
        mime.AddPart().SetName("greeting");
        easy.SetOption(CurlOption.Mimepost, mime);
        transfer.IsAddedToMulti = false;

        easy.Reset();
        easy.Perform();

        Assert.AreEqual(1, transfer.ResetCount);
        Assert.IsNull(transfer.PerformedWith!.Http.MimePost);
    }
}
