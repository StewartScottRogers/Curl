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
