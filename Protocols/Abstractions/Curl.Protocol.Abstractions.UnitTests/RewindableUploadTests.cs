namespace Curl.Protocol.Abstractions.UnitTests;

/// <summary>Pins what an upload says of itself when it does not track its reads.</summary>
[TestClass]
public sealed class RewindableUploadTests
{
    [TestMethod]
    public void HasBeenRead_ImplementationThatDoesNotSay_IsFalse()
    {
        IRewindableUpload upload = new Silent();

        Assert.IsFalse(upload.HasBeenRead);
    }

    [TestMethod]
    public void WaitsInReadThatMaxTimeAborts_ImplementationThatDoesNotSay_IsFalse()
    {
        IRewindableUpload upload = new Silent();

        Assert.IsFalse(upload.WaitsInReadThatMaxTimeAborts);
    }

    private sealed class Silent : IRewindableUpload
    {
        public bool CanRewind => false;
    }
}
