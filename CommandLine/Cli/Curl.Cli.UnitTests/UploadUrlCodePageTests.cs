namespace Curl.Cli;

/// <summary>
/// Pins the bytes a <c>-T</c> file name is percent-encoded in when appended to the URL (BL-4928): UTF-8 on
/// every platform, since Windows' curl is a Unicode build (ADR-1542).
/// </summary>
[TestClass]
public sealed class UploadUrlCodePageTests
{
    [TestMethod]
    public void AppendLocalFileName_NonAsciiName_UsesUtf8Bytes()
    {
        string url = UploadUrl.AppendLocalFileNameWhenUrlNamesNoFile("http://h/up/", "ünï.txt");

        Assert.AreEqual("http://h/up/%C3%BCn%C3%AF.txt", url);
    }

    [TestMethod]
    public void EscapeBaseName_NonAsciiName_EncodesAsUtf8()
    {
        Assert.AreEqual("%C3%BCn%C3%AF.txt", UploadUrl.EscapeBaseName("ünï.txt"));
    }
}
