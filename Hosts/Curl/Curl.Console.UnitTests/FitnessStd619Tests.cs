using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins STD-619 on <see cref="StandardInputUploadStream" /> (BL-7157, ADR-1805): <c>-T .</c> on Windows, which curl reads
/// through a socket, can never be rewound once read, whatever standard input is.
/// </summary>
[TestClass]
public sealed class FitnessStd619Tests
{
    [TestMethod]
    public void Over_InputReadThroughASocket_CannotRewindOnceReadThoughAFileIsRedirectedIntoIt()
    {
        using MemoryStream file = new([1, 2, 3]);
        using StandardInputUploadStream upload = StandardInputUploadStream.Over(file, () => null, readsThroughSocket: true);

        bool beforeReading = upload.CanRewind;
        _ = upload.Read(new byte[1], 0, 1);

        Assert.IsTrue(beforeReading);
        Assert.IsFalse(upload.CanRewind);
        Assert.IsNotInstanceOfType<IUploadRewinder>(upload);
    }

    [TestMethod]
    public void RewindToStart_RateLimitedFileRedirectedIntoStandardInput_SendsItWholeAgain()
    {
        using MemoryStream file = new([1, 2, 3]);
        using StandardInputUploadStream input = StandardInputUploadStream.Over(file, () => null);
        using RateLimitedUploadStream upload = RateLimitedUploadStream.Over(input, 1000, TimeProvider.System);
        IUploadRewinder rewinder = Assert.IsInstanceOfType<IUploadRewinder>(upload);
        bool readBefore = rewinder.HasBeenRead;
        _ = upload.Read(new byte[3], 0, 3);

        string? failure = rewinder.RewindToStart();

        byte[] again = new byte[3];
        Assert.IsNull(failure);
        Assert.IsFalse(readBefore);
        Assert.IsTrue(rewinder.HasBeenRead);
        Assert.AreEqual(3, upload.Read(again, 0, 3));
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, again);
    }

    [TestMethod]
    public void Over_RateLimitedPipe_IsNoRewinder()
    {
        using StandardInputUploadStream input = new(new MemoryStream([1]));

        using RateLimitedUploadStream upload = RateLimitedUploadStream.Over(input, 1000, TimeProvider.System);

        Assert.IsNotInstanceOfType<IUploadRewinder>(upload);
    }

    [TestMethod]
    [DataRow(".", true, true)]
    [DataRow("-", true, false)]
    [DataRow(".", false, false)]
    public void ReadsThroughSocket_IsTrueForADotOnWindowsOnly(string uploadFile, bool runsOnWindows, bool expected) =>
        Assert.AreEqual(expected, StandardInputUploadStream.ReadsThroughSocket(uploadFile, runsOnWindows));
}
