using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins the half of STD-348 (BL-6503) that sits in the HTTP handler: an absolute <c>Location</c>
/// whose host holds a byte that is not UTF-8 reaches the redirect follower marked as header bytes
/// (<see cref="HeaderByteText" />), which is how <c>Curl.Core</c>'s follower tells it from a host typed as text
/// and refuses it with exit 3 (its own tests: <c>FitnessStd348Tests</c> in <c>Curl.Core.UnitTests</c>).
/// </summary>
[TestClass]
public sealed class FitnessStd348Tests
{
    [TestMethod]
    public void Resolve_AbsoluteLocationHostWithALoneLatin1Byte_KeepsTheByteMarkedAsAHeaderByte()
    {
        string resolved = HttpRedirectLocation.Resolve(CurlUrl.Parse("http://127.0.0.1:18870/"), "http://café.localhost:18871/");

        Assert.AreEqual("http://caf.localhost:18871/", resolved);
        Assert.IsTrue(HeaderByteText.HasMarks(resolved));
    }
}
