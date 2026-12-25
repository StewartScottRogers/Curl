using Libcurl.Misc.Strings;

namespace Libcurl.UnitTests.Misc.Strings;

// curl 8.24.0's lib1301 additions (BL-6788): curl_strnequal stops at the byte limit.
public sealed partial class CurlStringsTests
{
    [TestMethod]
    public void StrNEqual_TextOfExactlyTheLimit_MatchesWithoutATerminator()
    {
        Assert.IsTrue(CurlStrings.StrNEqual("abc", "ABC", 3));
    }

    [TestMethod]
    public void StrNEqual_ALimitOfZero_MatchesAnything()
    {
        Assert.IsTrue(CurlStrings.StrNEqual("abc", string.Empty, 0));
    }
}
