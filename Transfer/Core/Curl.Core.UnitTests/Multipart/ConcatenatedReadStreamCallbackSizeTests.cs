using Curl.Protocol.Abstractions;

namespace Curl.Core.Multipart;

/// <summary>
/// Pins that a callback segment with a known size is read no further than that size and fails the read when it
/// ends before it, as curl 8.24.0's <c>read_part_content</c> does for every part with a <c>datasize</c> (BL-6827).
/// </summary>
[TestClass]
public sealed class ConcatenatedReadStreamCallbackSizeTests
{
    [TestMethod]
    public void Read_CallbackGivesMoreThanItsKnownSize_YieldsOnlyTheKnownSizeThenTheEnd()
    {
        using ConcatenatedReadStream stream = new(
            [new MemoryStream([1, 2, 3, 4, 5], writable: false), new MemoryStream([9], writable: false)],
            callbackSegments: [0],
            callbackLengths: new Dictionary<int, long> { [0] = 3 });
        byte[] buffer = new byte[16];

        int read = stream.Read(buffer, 0, buffer.Length);

        Assert.AreEqual(4, read);
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 9 }, buffer[..read]);
        Assert.AreEqual(0, stream.Read(buffer, 0, buffer.Length));
    }

    [TestMethod]
    public async Task ReadAsync_CallbackGivesMoreThanItsKnownSize_YieldsOnlyTheKnownSizeThenTheEnd()
    {
        await using ConcatenatedReadStream stream = new(
            [new MemoryStream([1, 2, 3, 4, 5], writable: false)],
            callbackSegments: [0],
            callbackLengths: new Dictionary<int, long> { [0] = 2 });
        byte[] buffer = new byte[16];

        int first = await stream.ReadAsync(buffer, CancellationToken.None);
        int second = await stream.ReadAsync(buffer, CancellationToken.None);

        Assert.AreEqual(2, first);
        Assert.AreEqual(0, second);
    }

    [TestMethod]
    public void Read_CallbackEndsBeforeItsKnownSize_ThrowsARequestBodyReadFailure()
    {
        using ConcatenatedReadStream stream = new(
            [new MemoryStream([1, 2], writable: false)],
            callbackSegments: [0],
            callbackLengths: new Dictionary<int, long> { [0] = 5 });
        byte[] buffer = new byte[16];

        Assert.AreEqual(2, stream.Read(buffer, 0, buffer.Length));
        Assert.ThrowsExactly<RequestBodyReadFailedException>(() => stream.Read(buffer, 0, buffer.Length));
    }

    [TestMethod]
    public async Task ReadAsync_CallbackGivesNothingAtAll_ThrowsARequestBodyReadFailure()
    {
        await using ConcatenatedReadStream stream = new(
            [new MemoryStream([], writable: false)],
            callbackSegments: [0],
            callbackLengths: new Dictionary<int, long> { [0] = 1 });
        byte[] buffer = new byte[16];

        await Assert.ThrowsExactlyAsync<RequestBodyReadFailedException>(async () =>
        {
            int read = await stream.ReadAsync(buffer, CancellationToken.None);
            Assert.Fail($"Read {read} bytes instead of failing.");
        });
    }

    [TestMethod]
    public void Read_CallbackWithUnknownSizeEndsEarly_IsJustTheEndOfData()
    {
        using ConcatenatedReadStream stream = new([new MemoryStream([1, 2], writable: false)], callbackSegments: [0]);
        byte[] buffer = new byte[16];

        Assert.AreEqual(2, stream.Read(buffer, 0, buffer.Length));
        Assert.AreEqual(0, stream.Read(buffer, 0, buffer.Length));
    }
}
