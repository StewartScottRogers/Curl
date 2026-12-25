namespace Curl.Core;

/// <summary>
/// STD-613: curl 8.24.0 follows an absolute <c>Location</c> holding a tab or another control byte after its authority,
/// sending and showing it percent-encoded (<c>/a%09b</c>); one in the authority still refuses the target (measured on
/// Windows, 2026-12-24).
/// </summary>
[TestClass]
public sealed class FitnessStd613Tests
{
    [TestMethod]
    [DataRow("http://h:1/a\tb", "http://h:1/a%09b", DisplayName = "tab in the path")]
    [DataRow("http://h/a?q\tr", "http://h/a?q%09r", DisplayName = "tab in the query")]
    [DataRow("http://h/a#f\tg", "http://h/a#f%09g", DisplayName = "tab in the fragment")]
    [DataRow("http://h?a\tb", "http://h?a%09b", DisplayName = "tab in the query of a URL with no path")]
    [DataRow("http://h/a\u0001b\u007Fc", "http://h/a%01b%7Fc", DisplayName = "other control bytes")]
    [DataRow("http://h/a b\tc?d e\tf", "http://h/a%20b%09c?d+e%09f", DisplayName = "tabs and spaces")]
    [DataRow("http://h\t:1/a", "http://h\t:1/a", DisplayName = "tab in the host kept")]
    [DataRow("http://u\tv@h/a", "http://u\tv@h/a", DisplayName = "tab in the user kept")]
    public void EncodedForFollow_ControlByte_IsEncodedAfterTheAuthority(string target, string expected) =>
        Assert.AreEqual(expected, RedirectFollower.EncodedForFollow(target));

    [TestMethod]
    public void SpacesEncodedForEffectiveUrl_Tab_IsEncodedToo() =>
        Assert.AreEqual("http://h/a%09b%20c", RedirectFollower.SpacesEncodedForEffectiveUrl("http://h/a\tb c"));
}
