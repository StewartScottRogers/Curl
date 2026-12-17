using Curl.Api.EngineContracts.Url;

namespace Curl.Engine;

// curl 8.24.0's lib1560 additions (BL-6788): a blank user is read back blank, also with CURLU_URLENCODE.
public sealed partial class ManagedCurlUrlHandleTests
{
    [TestMethod]
    [DataRow(CurlUrlFlags.None)]
    [DataRow(CurlUrlFlags.UrlEncode)]
    public void Get_BlankUser_ReturnsABlankUser(CurlUrlFlags flags)
    {
        using ManagedCurlUrlHandle url = Parsed("https://@example.com");

        Assert.AreEqual(string.Empty, GetOk(url, CurlUrlPart.User, flags));
    }
}
