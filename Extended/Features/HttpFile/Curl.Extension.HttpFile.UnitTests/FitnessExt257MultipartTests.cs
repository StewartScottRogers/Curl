using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Arguments;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.HttpFile;

/// <summary>EXT-257 (BL-7286, ADR-1883): in a multipart body each <c>&lt; file</c> and <c>&lt;@ file</c> line sends the file.</summary>
[TestClass]
public sealed class FitnessExt257MultipartTests
{
    private const string Head = "POST http://h/\nContent-Type: multipart/form-data; boundary=b\n\n--b\nContent-Disposition: form-data; name=\"f\"\n\n";

    [TestMethod]
    public void ArgumentsFor_AFileLineInAMultipartBody_SendsTheFilesBytesInItsPlace()
    {
        byte[] file = [0x7B, 0x7B, 0x00, 0xFF, 0xE9, 0x0A];

        byte[] body = SentBody(Head + "< ./body.txt\n--b--\n", file);

        CollectionAssert.AreEqual((byte[])[.. "--b\nContent-Disposition: form-data; name=\"f\"\n\n"u8, .. file, .. "\n--b--"u8], body);
    }

    [TestMethod]
    public void ArgumentsFor_AnAtFileLineInAMultipartBody_SendsItsTextWithVariablesSubstituted()
    {
        byte[] body = SentBody("@who = world\n" + Head + "<@ ./body.txt\n--b--\n", Encoding.UTF8.GetBytes("hello {{who}}"));

        CollectionAssert.AreEqual("--b\nContent-Disposition: form-data; name=\"f\"\n\nhello world\n--b--"u8.ToArray(), body);
    }

    [TestMethod]
    [DataRow("< ./missing.txt", "http-file: cannot read './missing.txt'")]
    [DataRow("<@latin1 ./body.txt", "http-file: '<@latin1 ./body.txt' is not supported; only '<@ file' is")]
    public void ArgumentsFor_AFileLineThatCannotBeSent_FailsWithExit2(string line, string message)
    {
        ArgumentExpansionException failure = Assert.ThrowsExactly<ArgumentExpansionException>(() => SentBody(Head + line + "\n--b--\n", [1]));

        Assert.AreEqual((CurlExitCode.FailedInit, message), (failure.ExitCode, failure.Message));
    }

    [TestMethod]
    public void ArgumentsFor_AFileLineAmongTheLinesOfAnotherBody_IsSentAsWritten()
    {
        byte[] body = SentBody("POST http://h/\nAccept: */*\nContent-Type: text/plain\n\na\n< ./body.txt\n", [1]);

        CollectionAssert.AreEqual("a\n< ./body.txt"u8.ToArray(), body);
    }

    private static byte[] SentBody(string text, byte[] bodyFile)
    {
        Dictionary<string, byte[]> files = new(StringComparer.Ordinal) { ["a.http"] = Encoding.UTF8.GetBytes(text), ["./body.txt"] = bodyFile };
        IReadOnlyList<string> arguments = new HttpFileArgumentExpander().ArgumentsFor(new ClaimedArguments("a.http", [], []), new ArgumentExpansionContext(_ => null, path => files.GetValueOrDefault(path)));
        return SurrogateEscapeUtf8.Encoding.GetBytes(arguments[arguments.ToList().IndexOf("--data-raw") + 1]);
    }
}
