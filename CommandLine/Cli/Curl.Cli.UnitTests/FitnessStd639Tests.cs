using System.Text;

namespace Curl.Cli;

/// <summary>
/// Pins STD-639 (BL-7502): a <c>url</c> line in <c>.curlrc</c> with an empty value ends its option group's URLs, so the
/// ones that follow it, on the command line too, are not fetched. Measured with curl 8.24.0 on Windows and Linux.
/// </summary>
[TestClass]
public sealed class FitnessStd639Tests
{
    private const string Curlrc = "/home/.curlrc";

    private const string First = "http://127.0.0.1:1/first";

    private const string Last = "http://127.0.0.1:1/last";

    [TestMethod]
    [DataRow("url = \"\"\n", DisplayName = "url")]
    [DataRow("expand-url = \"{{V}}\"\n", DisplayName = "expand-url of a variable that is not set")]
    public void Parse_BlankUrlInTheDefaultConfigFile_LeavesNoUrl(string curlrc)
    {
        CommandLineParseResult result = Parse(curlrc, Last);

        CollectionAssert.AreEqual(CommandLineRefusal.NoUrlSpecified().StandardErrorLines.ToArray(), result.Refusal!.StandardErrorLines.ToArray());
    }

    [TestMethod]
    public void Parse_BlankUrlAfterAUrl_KeepsOnlyTheUrlBeforeIt()
    {
        CommandLineParseResult result = Parse($"url = {First}\nurl = \"\"\n", Last);

        CollectionAssert.AreEqual(new[] { First }, result.Options!.Urls.ToArray());
    }

    [TestMethod]
    public void Parse_BlankUrlAndNoArguments_SaysThatNoUrlWasSpecified()
    {
        CommandLineParseResult result = Parse("url = \"\"\n");

        CollectionAssert.AreEqual(CommandLineRefusal.NoUrlSpecified().StandardErrorLines.ToArray(), result.Refusal!.StandardErrorLines.ToArray());
    }

    [TestMethod]
    public void Parse_GroupsAfterOneABlankUrlEnded_AreNotRun()
    {
        CommandLineParseResult result = Parse($"url = {First}\nurl = \"\"\n", Last, "--next", Last, "--next", Last);

        Assert.HasCount(1, result.Groups);
        Assert.IsNull(result.RefusalAfterGroups);
    }

    [TestMethod]
    public void Parse_GroupWithoutAUrlAfterOneABlankUrlEnded_IsStillRefused()
    {
        CommandLineParseResult result = Parse($"url = {First}\nurl = \"\"\n", "--next", "-s");

        Assert.HasCount(1, result.Groups);
        Assert.IsNotNull(result.RefusalAfterGroups);
    }

    [TestMethod]
    public void Parse_BlankUserAgentInTheDefaultConfigFile_KeepsTheUrl()
    {
        CommandLineParseResult result = Parse("user-agent = \"\"\n", Last);

        CollectionAssert.AreEqual(new[] { Last }, result.Options!.Urls.ToArray());
    }

    private static CommandLineParseResult Parse(string curlrc, params string[] arguments)
    {
        RecordingDataFileReader reader = new();
        reader.Files[Curlrc] = Encoding.UTF8.GetBytes(curlrc);
        DefaultConfigFileSearch search = new(name => name == "CURL_HOME" ? "/home" : null, false, null, null);
        return CommandLineParser.Parse(arguments, _ => true, new ConsolePasswordPrompt(TextWriter.Null, static () => throw new InvalidOperationException()), reader, search);
    }
}
