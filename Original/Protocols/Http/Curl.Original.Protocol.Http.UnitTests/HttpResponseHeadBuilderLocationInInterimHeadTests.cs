using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http.UnitTests;

[TestClass]
public class HttpResponseHeadBuilderLocationInInterimHeadTests
{
    [TestMethod]
    public void AddLine_LocationInA103HeadThenADifferentOneInTheFinalHead_AcceptsBoth()
    {
        // curl 8.24.0 reads Location only from status 200 up (upstream test1816, BL-6839).
        HttpResponseHeadBuilder builder = new();
        builder.StartHead(Line("HTTP/1.1 103 Early Hints"), 103);
        builder.AddLine(Line("Location: tricky-thing"));
        builder.EndHead(Line(string.Empty));
        builder.StartHead(Line("HTTP/1.1 301 Moved Permanently"), 301);

        builder.AddLine(Line("Location: over-there"));
        builder.EndHead(Line(string.Empty));

        Assert.AreEqual("over-there", builder.LastHeader.Value);
    }

    [TestMethod]
    public void AddLine_TwoDifferentLocationsInTheFinalHead_RefusesWithExit8()
    {
        HttpResponseHeadBuilder builder = new();
        builder.StartHead(Line("HTTP/1.1 301 Moved Permanently"), 301);
        builder.AddLine(Line("Location: one"));

        HttpTransferException failure = Assert.ThrowsExactly<HttpTransferException>(() => builder.AddLine(Line("Location: two")));

        Assert.AreEqual(CurlExitCode.WeirdServerReply, failure.ExitCode);
    }

    [TestMethod]
    public void AddLine_LocationInA103HeadIsNotKept_AFinalLocationDoesNotClashWithIt()
    {
        HttpResponseHeadBuilder builder = new();
        builder.StartHead(Line("HTTP/1.1 103 Early Hints"), 103);
        builder.AddLine(Line("Location: a"));
        builder.AddLine(Line("Location: b"));
        builder.EndHead(Line(string.Empty));
        builder.StartHead(Line("HTTP/1.1 200 OK"), 200);

        builder.AddLine(Line("Location: c"));

        Assert.AreEqual("c", builder.PendingHeader.Value);
    }

    private static HttpLine Line(string content) => HttpLine.Split(Encoding.Latin1.GetBytes(content + "\r\n"));
}
