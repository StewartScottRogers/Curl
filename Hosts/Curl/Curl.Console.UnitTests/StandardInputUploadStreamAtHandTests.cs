namespace Curl.Console;

/// <summary>
/// Pins which standard input says it is at hand, so that the request head waits for its first bytes and goes out with them
/// (BL-7608): a file with bytes in it does; a pipe, a terminal, a device and standard input read through a socket do not,
/// since a silent one must never hold the head back.
/// </summary>
[TestClass]
public sealed class StandardInputUploadStreamAtHandTests
{
    [TestMethod]
    [DataRow(3, true, DisplayName = "a file")]
    [DataRow(0, false, DisplayName = "an empty file, or a device that seeks")]
    public void IsContentAtHand_OverSeekableStandardInput_SaysWhetherItHasBytes(int length, bool atHand)
    {
        using StandardInputUploadStream stream = StandardInputUploadStream.Over(new MemoryStream(new byte[length]), () => null);

        Assert.AreEqual(atHand, stream.IsContentAtHand);
    }

    [TestMethod]
    public void IsContentAtHand_OverStandardInputOpenedAsAFile_IsTrue()
    {
        using StandardInputUploadStream stream = StandardInputUploadStream.Over(new PipeStandingIn(), () => new MemoryStream([1]));

        Assert.IsTrue(stream.IsContentAtHand);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "a pipe or a terminal")]
    [DataRow(true, DisplayName = "read through a socket, whatever it is")]
    public void IsContentAtHand_OverStandardInputThatMayBeSilent_IsFalse(bool readsThroughSocket)
    {
        using StandardInputUploadStream stream = StandardInputUploadStream.Over(new PipeStandingIn(), () => null, readsThroughSocket);

        Assert.IsFalse(stream.IsContentAtHand);
    }

    private sealed class PipeStandingIn : MemoryStream
    {
        public override bool CanSeek => false;
    }
}
