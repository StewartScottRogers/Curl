namespace Curl.Protocol.Abstractions;

/// <summary>
/// Pins that a control character or a space in a URL's user, password, path, query or fragment is rejected
/// as that part's error, after the <c>--disallow-username-in-url</c> check, as curl 8.23.0 does (the mingw
/// build's <c>curl -sS</c>, measured 2026-12-03, BL-6296): <c>Bad user</c>, <c>Bad password</c>,
/// <c>Bad path</c>, <c>Bad query</c> and <c>Bad fragment</c>, exit 3, and exit 67 where the option applies.
/// </summary>
[TestClass]
public sealed class CurlUrlBlankPartRejectionTests
{
    [TestMethod]
    [DataRow("http://u ser@h/", CurlUrlRejection.BadUser, "Bad user")]
    [DataRow("http://u @h/", CurlUrlRejection.BadUser, "Bad user")]
    [DataRow("http://u ser:p w@h/", CurlUrlRejection.BadUser, "Bad user")]
    [DataRow("http://u ser@h x/", CurlUrlRejection.BadUser, "Bad user")]
    [DataRow("http://u ser@h:8 0/", CurlUrlRejection.BadUser, "Bad user")]
    [DataRow("http://a b@c@h/", CurlUrlRejection.BadUser, "Bad user")]
    [DataRow("http://u:p w@h/", CurlUrlRejection.BadPassword, "Bad password")]
    [DataRow("http://u:p w@h x/", CurlUrlRejection.BadPassword, "Bad password")]
    [DataRow("http://u:p;a b@h/", CurlUrlRejection.BadPassword, "Bad password")]
    [DataRow("imap://u ;AUTH=x@h/", CurlUrlRejection.BadUser, "Bad user")]
    [DataRow("imap://u:p w;AUTH=x@h/", CurlUrlRejection.BadPassword, "Bad password")]
    [DataRow("imap://u:p;AUTH=a b@h/", CurlUrlRejection.MalformedInput, "Malformed input to a URL function")]
    [DataRow("http://h/a b", CurlUrlRejection.BadPath, "Bad path")]
    [DataRow("http://h/ ", CurlUrlRejection.BadPath, "Bad path")]
    [DataRow("http://h/a\x01" + "b", CurlUrlRejection.BadPath, "Bad path")]
    [DataRow("http://h/\x7f", CurlUrlRejection.BadPath, "Bad path")]
    [DataRow("http://h/%zz b", CurlUrlRejection.BadPath, "Bad path")]
    [DataRow("http:/h/a b", CurlUrlRejection.BadPath, "Bad path")]
    [DataRow("h/a b", CurlUrlRejection.BadPath, "Bad path")]
    [DataRow("ftp://h/a b", CurlUrlRejection.BadPath, "Bad path")]
    [DataRow("http://u@h/a b", CurlUrlRejection.BadPath, "Bad path")]
    [DataRow("http://:@h/a b", CurlUrlRejection.BadPath, "Bad path")]
    [DataRow("file:///a b", CurlUrlRejection.BadPath, "Bad path")]
    [DataRow("file://localhost/a b", CurlUrlRejection.BadPath, "Bad path")]
    [DataRow("file:///a\x01", CurlUrlRejection.BadPath, "Bad path")]
    [DataRow("http://h/?a b", CurlUrlRejection.BadQuery, "Bad query")]
    [DataRow("http://h?a b", CurlUrlRejection.BadQuery, "Bad query")]
    [DataRow("http://h/a b?c d", CurlUrlRejection.BadQuery, "Bad query")]
    [DataRow("http://u@h?a b", CurlUrlRejection.BadQuery, "Bad query")]
    [DataRow("file:///a b?c d", CurlUrlRejection.BadQuery, "Bad query")]
    [DataRow("http://h/#a b", CurlUrlRejection.BadFragment, "Bad fragment")]
    [DataRow("http://h#a b", CurlUrlRejection.BadFragment, "Bad fragment")]
    [DataRow("http://h/a b#c d", CurlUrlRejection.BadFragment, "Bad fragment")]
    [DataRow("http://h/?a b#c d", CurlUrlRejection.BadFragment, "Bad fragment")]
    [DataRow("http://h/a b?c d#e f", CurlUrlRejection.BadFragment, "Bad fragment")]
    [DataRow("file:///a#b c", CurlUrlRejection.BadFragment, "Bad fragment")]
    [DataRow("file:///a b#c d", CurlUrlRejection.BadFragment, "Bad fragment")]
    // Parts checked earlier than the path, query and fragment keep their own errors.
    [DataRow("http://h x/#a b", CurlUrlRejection.BadHostname, "Bad hostname")]
    [DataRow("http://h:8 0/a b", CurlUrlRejection.BadPortNumber, "Port number was not a decimal number between 0 and 65535")]
    [DataRow("ht tp://h/a b", CurlUrlRejection.BadPortNumber, "Port number was not a decimal number between 0 and 65535")]
    [DataRow("file://a b/c", CurlUrlRejection.BadFileUrl, "Bad file:// URL")]
    [DataRow("http:////h x/", CurlUrlRejection.BadSlashes, "Unsupported number of slashes following scheme")]
    public void TryParse_WithABlankInAPart_RejectsAsThatPart(string text, CurlUrlRejection expected, string expectedMessage)
    {
        bool accepted = CurlUrl.TryParse(text, pathAsIs: false, out CurlUrl? url, out CurlUrlRejection rejection);

        Assert.IsFalse(accepted);
        Assert.IsNull(url);
        Assert.AreEqual(expected, rejection);
        Assert.AreEqual(expectedMessage, rejection.ToCurlMessage());
    }

    [TestMethod]
    [DataRow("http://u ser@h/")]
    [DataRow("http://u:p w@h/")]
    [DataRow("http://u@h/a b")]
    [DataRow("http://u@h/?a b")]
    [DataRow("http://u@h/#a b")]
    [DataRow("http://u@h /")]
    [DataRow("http://:@h/a b")]
    [DataRow("http://u ser@h x/")]
    [DataRow("http://u ser@h:8 0/")]
    public void TryParseDisallowingUser_WithUserInformationAndABlank_RejectsTheUserFirst(string text)
    {
        bool accepted = CurlUrl.TryParseDisallowingUser(text, pathAsIs: false, out CurlUrl? url, out CurlUrlRejection rejection);

        Assert.IsFalse(accepted);
        Assert.IsNull(url);
        Assert.AreEqual(CurlUrlRejection.UserNotAllowed, rejection);
    }

    [TestMethod]
    [DataRow("http://h/a b", CurlUrlRejection.BadPath)]
    [DataRow("http://h/?a b", CurlUrlRejection.BadQuery)]
    [DataRow("http://h/#a b", CurlUrlRejection.BadFragment)]
    [DataRow("http://h x/a b", CurlUrlRejection.BadHostname)]
    [DataRow("file:///a b", CurlUrlRejection.BadPath)]
    public void TryParseDisallowingUser_WithABlankAndNoUserInformation_RejectsAsThePart(string text, CurlUrlRejection expected)
    {
        bool accepted = CurlUrl.TryParseDisallowingUser(text, pathAsIs: false, out _, out CurlUrlRejection rejection);

        Assert.IsFalse(accepted);
        Assert.AreEqual(expected, rejection);
    }

    [TestMethod]
    public void TryParse_WithNoBlank_AcceptsUserPasswordPathQueryAndFragment()
    {
        bool accepted = CurlUrl.TryParse("http://u:p@h/a?b#c", pathAsIs: false, out CurlUrl? url, out CurlUrlRejection rejection);

        Assert.IsTrue(accepted);
        Assert.IsNotNull(url);
        Assert.AreEqual(CurlUrlRejection.None, rejection);
    }
}
