using Curl.Protocol.Abstractions;

namespace Curl.Engine.UnitTests;

/// <summary>Pins that counting an upload's reads does not hide that it was read, or how to rewind it (EXT-321).</summary>
[TestClass]
public sealed class ReadCountingStreamRewindTests
{
    [TestMethod]
    public void Over_UploadThatDoesNotRewind_SaysWhatTheUploadSays()
    {
        using ReadCountingStream counted = ReadCountingStream.Over(new Piped());

        Assert.IsTrue(counted.HasBeenRead);
        Assert.IsTrue(counted.BlocksWhileRead);
        Assert.IsTrue(counted.WaitsInReadThatMaxTimeAborts);
        Assert.IsFalse(counted.CanRewind);
        Assert.IsNotInstanceOfType<IUploadRewinder>(counted);
    }

    [TestMethod]
    public void Over_PlainStream_WasNotReadAndCanRewind()
    {
        using ReadCountingStream counted = ReadCountingStream.Over(new MemoryStream());

        Assert.IsFalse(counted.HasBeenRead);
        Assert.IsFalse(counted.BlocksWhileRead);
        Assert.IsFalse(counted.WaitsInReadThatMaxTimeAborts);
        Assert.IsTrue(counted.CanRewind);
    }

    [TestMethod]
    public void Over_Rewinder_RewindsThroughIt()
    {
        using ReadCountingStream counted = ReadCountingStream.Over(new Rewinder());

        IUploadRewinder rewinder = (IUploadRewinder)counted;

        Assert.IsTrue(rewinder.HasBeenRead);
        Assert.AreEqual("rewound", rewinder.RewindToStart());
    }

    private sealed class Piped : MemoryStream, IRewindableUpload
    {
        public bool CanRewind => false;

        public bool BlocksWhileRead => true;

        public bool WaitsInReadThatMaxTimeAborts => true;

        public bool HasBeenRead => true;
    }

    private sealed class Rewinder : MemoryStream, IUploadRewinder
    {
        public bool HasBeenRead => true;

        public string? RewindToStart() => "rewound";
    }
}
