using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>Pins that <c>--limit-rate</c>'s wrapper does not hide that standard input was read already (EXT-321).</summary>
[TestClass]
public sealed class RateLimitedUploadReadStateTests
{
    [TestMethod]
    public void HasBeenRead_WrappedStandardInput_FollowsIt()
    {
        StandardInputUploadStream input = new(new MemoryStream([1, 2]));
        using RateLimitedUploadStream limited = new(input, 1000, TimeProvider.System);
        Assert.IsFalse(limited.HasBeenRead);

        input.ReadByte();

        Assert.IsTrue(limited.HasBeenRead);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void BlocksWhileRead_WrappedStandardInput_FollowsIt(bool blocks)
    {
        using RateLimitedUploadStream limited = new(StandardInputUploadStream.Over(new UnseekableInput(), static () => null, blocksWhileRead: blocks), 1000, TimeProvider.System);

        Assert.AreEqual(blocks, limited.BlocksWhileRead);
    }

    [TestMethod]
    [DataRow("-", true, null, true)]
    [DataRow("-", false, 20, true)]
    [DataRow(".", false, null, false)]
    [DataRow(".", false, 0, false, DisplayName = "-T . under -m 0, which sets no limit")]
    [DataRow(".", false, 20, true, DisplayName = "-T . under -m, off Windows")]
    [DataRow(".", true, 20, false, DisplayName = "-T . under -m, on Windows")]
    public void BlocksCurl_StandardInputUpload_IsAsMeasuredWithCurl(string uploadFile, bool runsOnWindows, int? maxTimeSeconds, bool expected)
    {
        TimeSpan? maxTime = maxTimeSeconds is { } seconds ? TimeSpan.FromSeconds(seconds) : null;

        Assert.AreEqual(expected, StandardInputUploadStream.BlocksCurl(uploadFile, runsOnWindows, maxTime));
    }

    [TestMethod]
    public void BlocksWhileRead_WrappedStreamThatCannotTell_IsFalse()
    {
        using RateLimitedUploadStream limited = new(new MemoryStream(), 1000, TimeProvider.System);

        Assert.IsFalse(limited.BlocksWhileRead);
    }

    [TestMethod]
    public void BlocksWhileRead_StandardInputThatIsAFile_IsFalse()
    {
        using StandardInputUploadStream input = StandardInputUploadStream.Over(new MemoryStream(), static () => null, blocksWhileRead: true);

        Assert.IsFalse(input.BlocksWhileRead);
    }

    private sealed class UnseekableInput : MemoryStream
    {
        public override bool CanSeek => false;
    }

    [TestMethod]
    public void HasBeenRead_WrappedStreamThatDoesNotSay_IsFalse()
    {
        using RateLimitedUploadStream limited = new(new MemoryStream(), 1000, TimeProvider.System);

        Assert.IsFalse(limited.HasBeenRead);
    }
}
