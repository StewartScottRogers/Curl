using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Arguments;

namespace Curl.Extension.HttpFile;

/// <summary>EXT-257 (ADR-1777): a <c>&lt;@ file</c> body line sends the file, and a method is read in any case.</summary>
[TestClass]
public sealed class FitnessExt257Tests
{
    private static readonly byte[] Latin1Bytes = [0x63, 0xE9];

    [TestMethod]
    public void ArgumentsFor_AnAtFileBody_SendsItsTextWithVariablesSubstituted()
    {
        IReadOnlyList<string> arguments = Expand("@who = world\nPOST http://h/\n\n<@ body.txt\n", "\uFEFFhello {{who}}\n");

        CollectionAssert.AreEqual(new[] { "--globoff", "http://h/", "-H", "Content-Type:", "--data-raw", "hello world\n" }, arguments.ToArray());
    }

    [TestMethod]
    [DataRow("POST http://h/\n\n<@ missing.txt", "http-file: cannot read 'missing.txt'")]
    [DataRow("POST http://h/\n\n<@latin1 body.txt", "http-file: '<@latin1 body.txt' is not supported; only '<@ file', alone in its body, is")]
    [DataRow("POST http://h/\n\n--b\n<@ body.txt\n--b--", "http-file: '<@ body.txt' is not supported; only '<@ file', alone in its body, is")]
    public void ArgumentsFor_AnAtFileThatCannotBeSent_FailsWithExit2(string text, string message)
    {
        ArgumentExpansionException failure = Assert.ThrowsExactly<ArgumentExpansionException>(() => Expand(text, "x"));

        Assert.AreEqual((CurlExitCode.FailedInit, message), (failure.ExitCode, failure.Message));
    }

    [TestMethod]
    public void ArgumentsFor_AnAtFileThatIsNotUtf8_FailsWithExit2()
    {
        ArgumentExpansionException failure = Assert.ThrowsExactly<ArgumentExpansionException>(() => Expand("POST http://h/\n\n<@ body.txt", Latin1Bytes));

        Assert.AreEqual((CurlExitCode.FailedInit, "http-file: 'body.txt' is not UTF-8 text; use '< file' to send it as it is"), (failure.ExitCode, failure.Message));
    }

    [TestMethod]
    [DataRow("QUERY http://h/", "QUERY")]
    [DataRow("delete http://h/", "DELETE")]
    public void ArgumentsFor_AMethodInAnyCaseOrQuery_IsTheMethod(string line, string method)
    {
        CollectionAssert.AreEqual(new[] { "-X", method, "--globoff", "http://h/" }, Expand(line, "x").ToArray());
    }

    private static IReadOnlyList<string> Expand(string text, string bodyFile) => Expand(text, Encoding.UTF8.GetBytes(bodyFile));

    private static IReadOnlyList<string> Expand(string text, byte[] bodyFile)
    {
        Dictionary<string, byte[]> files = new(StringComparer.Ordinal) { ["a.http"] = Encoding.UTF8.GetBytes(text), ["body.txt"] = bodyFile };
        return new HttpFileArgumentExpander().ArgumentsFor(new ClaimedArguments("a.http", [], []), new ArgumentExpansionContext(_ => null, path => files.GetValueOrDefault(path)));
    }
}
