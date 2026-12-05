using Libcurl.Global;

namespace Libcurl.UnitTests.Global;

[TestClass]
public sealed class CurlGlobalFlagsTests
{
    [TestMethod]
    public void Winsock_IsTwoAsCurl823Has()
    {
        Assert.AreEqual(2L, (long)CurlGlobalFlags.Winsock);
        Assert.AreEqual(3L, (long)CurlGlobalFlags.All);
    }

    [TestMethod]
    public void Win32_IsTheCompatibilityAliasOfWinsock()
    {
#pragma warning disable CS0618
        var alias = CurlGlobalFlags.Win32;
        Assert.AreEqual(2L, (long)alias);
#pragma warning restore CS0618
    }
}
