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
    [DataRow(false, 20, true, DisplayName = "-m off Windows")]
    [DataRow(false, 0, false, DisplayName = "-m 0 off Windows")]
    [DataRow(false, null, false, DisplayName = "no -m")]
    [DataRow(true, 20, false, DisplayName = "-m on Windows")]
    public void MaxTimeAbortsReads_IsAsMeasuredWithCurl(bool runsOnWindows, int? maxTimeSeconds, bool expected)
    {
        TimeSpan? maxTime = maxTimeSeconds is { } seconds ? TimeSpan.FromSeconds(seconds) : null;

        Assert.AreEqual(expected, StandardInputUploadStream.MaxTimeAbortsReads(runsOnWindows, maxTime));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task WaitsInReadThatMaxTimeAborts_FollowsTheReadOfASilentPipe(bool givesUp)
    {
        SilentInput silent = new();
        using StandardInputUploadStream input = StandardInputUploadStream.Over(silent, static () => null, givesUpReadAtMaxTime: givesUp);
        using RateLimitedUploadStream limited = new(input, 1000, TimeProvider.System);
        Assert.IsFalse(limited.WaitsInReadThatMaxTimeAborts);

        Task<int> answered = input.ReadAsync(new byte[4], CancellationToken.None).AsTask();
        Assert.AreEqual(givesUp, limited.WaitsInReadThatMaxTimeAborts);
        silent.Reading.SetResult(1);
        Assert.AreEqual(1, await answered);
        Assert.IsFalse(limited.WaitsInReadThatMaxTimeAborts);

        silent.Reading = new TaskCompletionSource<int>();
        Task<int> cancelled = input.ReadAsync(new byte[4], CancellationToken.None).AsTask();
        silent.Reading.SetCanceled(CancellationToken.None);
        await Assert.ThrowsAsync<OperationCanceledException>(() => cancelled);
        Assert.AreEqual(givesUp, limited.WaitsInReadThatMaxTimeAborts);

        silent.Reading = new TaskCompletionSource<int>();
        silent.Reading.SetResult(2);
        Assert.AreEqual(2, await input.ReadAsync(new byte[4], CancellationToken.None));
        Assert.IsFalse(limited.WaitsInReadThatMaxTimeAborts);
    }

    private sealed class SilentInput : MemoryStream
    {
        public TaskCompletionSource<int> Reading { get; set; } = new();

        public override bool CanSeek => false;

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => new(Reading.Task);
    }

    [TestMethod]
    public void BlocksWhileRead_WrappedStreamThatCannotTell_IsFalse()
    {
        using RateLimitedUploadStream limited = new(new MemoryStream(), 1000, TimeProvider.System);

        Assert.IsFalse(limited.BlocksWhileRead);
        Assert.IsFalse(limited.WaitsInReadThatMaxTimeAborts);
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
