using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// BL-7554: no <c>Location</c> value ends the run, and a drive written with <c>|</c> or ending the value is read as the
/// URL parser reads it.
/// </summary>
[TestClass]
public sealed class HttpRedirectLocationDriveLetterTests
{
    private static readonly CurlUrl RequestUrl = CurlUrl.Parse("http://127.0.0.1:8000/a/b");

    private static readonly string[] Schemes = ["file:", "FILE:", "http:", "https:", "ftp:", "c:", "x:", "mailto:", string.Empty];

    private static readonly string[] Rests =
    [
        "", "/", "//", "///", "////", "c|", "c:", "c", "|", ":", "/c|", "/c:", "//c|", "//c:", "//c|\\x", "//c|/x", "//c:\\x",
        "//c:/x", "//c:x", "//c|x", "///c|", "///c:x", "//c|?q", "//c|#f", "//c:?q", "//host", "//host/", "//localhost",
        "//localhost/", "//LOCALHOST/c|", "//127.0.0.1/", "//127.0.0.1/c:", "//?", "//#", "//@", "//:", "//[", "//]", "//%",
        "//..", "//.", "\\", "\\\\c|", "?", "#", " ", "// ", "//c| ", "//\t", "//\0", "//é", "/%2e%2e/c|", "//c|/..", "//c|/../..",
    ];

    [TestMethod]
    public void Find_AnyOddValueWithDriveLettersOnOrOff_DoesNotThrow()
    {
        foreach (string scheme in Schemes)
        {
            foreach (string rest in Rests)
            {
                string location = scheme + rest;
                if (location.Length == 0)
                {
                    continue;
                }

                var head = new HttpResponseHead(new HttpStatusLine(HttpVersion.Version11, 200, "OK"), [new HttpResponseHeader("Location", location)], ReadOnlyMemory<byte>.Empty, ReadOnlyMemory<byte>.Empty);

                Assert.IsNotNull(HttpRedirectLocation.Find(RequestUrl, head), location);
                Assert.IsNotNull(HttpRedirectLocation.Resolve(RequestUrl, location, driveLetters: true), location);
                Assert.IsNotNull(HttpRedirectLocation.Resolve(RequestUrl, location, driveLetters: false), location);
            }
        }
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    [DataRow("file://c|", "file://c|")]
    [DataRow("file://c|\\x", "file://c|\\x")]
    [DataRow("file://c|/x", "file://c|/x")]
    [DataRow("file://c:", "file://c:")]
    [DataRow("file://c:\\x", "file://c:\\x")]
    [DataRow("file:///c|/x", "file://c|/x")]
    public void Resolve_ADriveLetterFileUrlOnWindows_KeepsTheDrive(string location, string expected)
    {
        Assert.AreEqual(expected, HttpRedirectLocation.Resolve(RequestUrl, location));
    }
}
