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
    public void HasBeenRead_WrappedStreamThatDoesNotSay_IsFalse()
    {
        using RateLimitedUploadStream limited = new(new MemoryStream(), 1000, TimeProvider.System);

        Assert.IsFalse(limited.HasBeenRead);
    }
}
