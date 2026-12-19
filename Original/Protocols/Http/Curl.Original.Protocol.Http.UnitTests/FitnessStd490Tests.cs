using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins STD-490 (BL-6908): <c>%{redirect_url}</c> keeps a <c>Location</c> that names no authority, or that holds a
/// space, as sent, and writes a relative one's spaces after its first <c>?</c> as <c>+</c>, its fragment's
/// included, as curl 8.24.0 does (measured 2026-12-18 with a 302 mock).
/// </summary>
[TestClass]
public sealed class FitnessStd490Tests
{
    private static readonly CurlUrl RequestUrl = CurlUrl.Parse("http://127.0.0.1:18731/raw/x?q");

    [TestMethod]
    [DataRow("mailto:x@y", "mailto:x@y", DisplayName = "unsupported scheme, no authority")]
    [DataRow("foo:bar@127.0.0.1:18732/echo", "foo:bar@127.0.0.1:18732/echo", DisplayName = "unknown scheme with user information")]
    [DataRow("HTTP://Ex%41mple.COM:80/a/../b?x y", "HTTP://Ex%41mple.COM:80/a/../b?x y", DisplayName = "a space keeps scheme case, escapes, port and dot segments")]
    [DataRow("HTTP://h/a b", "HTTP://h/a b", DisplayName = "a space in the path")]
    [DataRow("http://h/a b/..", "http://h/a b/..", DisplayName = "a space with a trailing dot segment")]
    [DataRow("HTTP://h/a/../b", "http://h/b", DisplayName = "no space: still normalized")]
    public void Resolve_AbsoluteLocationCurlCannotNormalize_IsKeptAsSent(string location, string expected) =>
        Assert.AreEqual(expected, HttpRedirectLocation.Resolve(RequestUrl, location, driveLetters: false));

    [TestMethod]
    [DataRow("/p?a b#c d", "http://127.0.0.1:18731/p?a+b#c+d", DisplayName = "query and fragment")]
    [DataRow("/p?a#c d", "http://127.0.0.1:18731/p?a#c+d", DisplayName = "fragment after a query")]
    [DataRow("/p#c d", "http://127.0.0.1:18731/p#c%20d", DisplayName = "fragment without a query")]
    [DataRow("/p?a b#c d#e f", "http://127.0.0.1:18731/p?a+b#c+d#e+f", DisplayName = "second hash")]
    [DataRow("/p#c d?e f", "http://127.0.0.1:18731/p#c%20d?e+f", DisplayName = "a question mark inside the fragment")]
    [DataRow("p?a#b c", "http://127.0.0.1:18731/raw/p?a#b+c", DisplayName = "relative path")]
    [DataRow("?q#a b", "http://127.0.0.1:18731/raw/x?q#a+b", DisplayName = "query only")]
    [DataRow("#a b", "http://127.0.0.1:18731/raw/x?q#a%20b", DisplayName = "fragment only keeps %20")]
    public void Resolve_RelativeLocationWithSpaces_WritesPlusAfterTheFirstQuestionMark(string location, string expected) =>
        Assert.AreEqual(expected, HttpRedirectLocation.Resolve(RequestUrl, location, driveLetters: false));
}
