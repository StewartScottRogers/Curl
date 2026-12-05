using Curl.Api.Codes;
using Libcurl.Easy;
using Libcurl.Mime;
using Libcurl.Options;
using Libcurl.UnitTests.Mime.Mime;

namespace Libcurl.UnitTests.Easy;

[TestClass]
public sealed class CurlEasyMimeDepthTests
{
    // libcurl's MAX_MIME_LEVELS: the structure counts one level, so 39 nested handles under the root are the deepest allowed.
    private const int DeepestAllowedNesting = 38;

    [TestMethod]
    public void Perform_AMimePostPastFortyLevels_AnswersTooLargeWithoutTransferring()
    {
        var transfer = new FakeEasyTransfer();
        using var easy = new CurlEasy(transfer, EasyOptionDispatch.Default);
        using CurlMime root = NestedMime(DeepestAllowedNesting + 1);
        easy.SetOption(CurlOption.Mimepost, root);

        CurlCode result = easy.Perform();

        Assert.AreEqual(CurlCode.TooLarge, result);
        Assert.IsNull(transfer.PerformedWith);
    }

    [TestMethod]
    public void Perform_AMimePostAtFortyLevels_Transfers()
    {
        var transfer = new FakeEasyTransfer();
        using var easy = new CurlEasy(transfer, EasyOptionDispatch.Default);
        using CurlMime root = NestedMime(DeepestAllowedNesting);
        easy.SetOption(CurlOption.Mimepost, root);

        easy.Perform();

        Assert.IsNotNull(transfer.PerformedWith);
    }

    [TestMethod]
    public void DupHandleOrNull_AMimePostPastFortyLevels_AnswersNullAndDupHandleThrows()
    {
        using var easy = new CurlEasy(new FakeEasyTransfer(), EasyOptionDispatch.Default);
        using CurlMime root = NestedMime(DeepestAllowedNesting + 1);
        easy.SetOption(CurlOption.Mimepost, root);

        Assert.IsNull(easy.DupHandleOrNull());
        Assert.ThrowsExactly<InvalidOperationException>(() => easy.DupHandle());
    }

    [TestMethod]
    public void DupHandleOrNull_ANormalHandleAndAFreedDeepMime_AnswersAHandle()
    {
        using var easy = new CurlEasy(new FakeEasyTransfer(), EasyOptionDispatch.Default);
        using CurlEasy? plain = easy.DupHandleOrNull();
        CurlMime root = NestedMime(DeepestAllowedNesting + 1);
        easy.SetOption(CurlOption.Mimepost, root);
        root.Dispose();

        using CurlEasy? afterFree = easy.DupHandleOrNull();

        Assert.IsNotNull(plain);
        Assert.IsNotNull(afterFree);
    }

    [TestMethod]
    public void PerformAndDupHandleOrNull_OnACleanedUpHandleWithADeepMime_ThrowObjectDisposed()
    {
        var easy = new CurlEasy(new FakeEasyTransfer(), EasyOptionDispatch.Default);
        using CurlMime root = NestedMime(DeepestAllowedNesting + 1);
        easy.SetOption(CurlOption.Mimepost, root);
        easy.Dispose();

        Assert.ThrowsExactly<ObjectDisposedException>(() => easy.Perform());
        Assert.ThrowsExactly<ObjectDisposedException>(() => easy.DupHandleOrNull());
    }

    // A root with one part, which holds a handle with one part, and so on: the root is level 1, so levels + 1 handles.
    private static CurlMime NestedMime(int nested)
    {
        var root = new CurlMime(new FakeMimeBuilder());
        CurlMime current = root;
        for (int i = 0; i < nested; i++)
        {
            var next = new CurlMime(new FakeMimeBuilder());
            current.AddPart().SetSubParts(next);
            current = next;
        }

        current.AddPart();
        return root;
    }
}
