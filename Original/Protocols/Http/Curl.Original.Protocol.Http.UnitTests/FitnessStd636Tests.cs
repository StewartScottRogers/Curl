using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins STD-636 (BL-7500): <c>%{redirect_url}</c> is the <c>Location</c> read into its parts and written back whatever its
/// scheme. Measured with curl 8.24.0 on Windows and Linux. The user information is taken out where the value is printed.
/// </summary>
[TestClass]
public sealed class FitnessStd636Tests
{
    private static readonly CurlUrl RequestUrl = CurlUrl.Parse("http://127.0.0.1:18636/a");

    [TestMethod]
    [DataRow("X://Y/Z", "x://Y/Z")]
    [DataRow("x://y", "x://y/")]
    [DataRow("a:/b", "a://b/")]
    [DataRow("foo:/a/b", "foo://a/b")]
    [DataRow("foo:///a/b", "foo://a/b")]
    [DataRow("foo:////a", "foo:////a")]
    [DataRow("Foo:80/a", "Foo:80/a")]
    [DataRow("x:", "x:")]
    [DataRow("x://", "x://")]
    [DataRow("x://y/a/../b?q", "x://y/b?q")]
    [DataRow("x://y?", "x://y/")]
    [DataRow("http://y/a?#", "http://y/a")]
    [DataRow("http://y/a?q#f", "http://y/a?q#f")]
    [DataRow("x://1.2.3/a", "x://1.2.0.3/a")]
    [DataRow("x://%41/", "x://A/")]
    [DataRow("//%41/x", "http://A/x")]
    [DataRow("x://y:/z", "x://y/z")]
    [DataRow("http://y:080/z", "http://y:80/z")]
    [DataRow("x://y:99999/", "x://y:99999/")]
    [DataRow("http://u:p@y:81/", "http://u:p@y:81/")]
    [DataRow("http://[FE80::0:1%25eth0]:/a", "http://[fe80::1%25eth0]/a")]
    [DataRow("file:/a/../b", "file:///b")]
    [DataRow("file://localhost/a", "file:///a")]
    public void Resolve_AbsoluteLocation_IsWrittenBackFromItsParts(string location, string expected) =>
        Assert.AreEqual(expected, HttpRedirectLocation.Resolve(RequestUrl, location));

    [TestMethod]
    [DataRow(40, false, DisplayName = "40 letters are a scheme")]
    [DataRow(41, true, DisplayName = "41 letters start a relative path")]
    public void Resolve_LongScheme_IsAPathAboveFortyCharacters(int length, bool isPath)
    {
        string location = new string('a', length) + "://h/";

        Assert.AreEqual(isPath ? "http://127.0.0.1:18636/" + location : location, HttpRedirectLocation.Resolve(RequestUrl, location));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    [DataRow("file:/c:/x", "file://c:/x")]
    [DataRow("file:///c:/x", "file://c:/x")]
    [DataRow("file://c:/x", "file://c:/x")]
    public void Resolve_FileLocationWithADriveOnWindows_LosesTheSlashBeforeTheDrive(string location, string expected) =>
        Assert.AreEqual(expected, HttpRedirectLocation.Resolve(RequestUrl, location));
}
