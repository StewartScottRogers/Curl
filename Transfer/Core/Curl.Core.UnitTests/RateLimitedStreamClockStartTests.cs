using Curl.Core.Fakes;

namespace Curl.Core;

/// <summary>
/// Pins that <see cref="RateLimitedStream" />'s clock starts at the first read or write, so the time spent connecting
/// is not allowance for the transfer (BL-7385).
/// </summary>
[TestClass]
public sealed class RateLimitedStreamClockStartTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.UnixEpoch;

    [TestMethod]
    public async Task WriteAsync_LongAfterConstruction_StillWaitsForEveryPiece()
    {
        FakeTimeProvider clock = new(Start);
        using RateLimitedStream limited = new(new MemoryStream(), 1024, clock);
        clock.Advance(TimeSpan.FromSeconds(5));

        await limited.WriteAsync(new byte[2048].AsMemory());

        Assert.AreEqual(TimeSpan.FromSeconds(7), clock.GetUtcNow() - Start);
    }
}
