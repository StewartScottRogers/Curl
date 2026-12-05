using System.Text;

namespace Curl.Cli;

/// <summary>
/// Pins CGR-052 (BL-3581) as ADR-1542 settles it: a UTF-8 <c>-K</c> file's <c>url</c> with user information
/// written raw keeps its text on every platform, since Windows' own curl is a Unicode build whose config file
/// bytes are UTF-8 text; the request side sends that text as UTF-8, the file's own bytes.
/// </summary>
[TestClass]
public sealed class Cgr052Tests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Parse_ConfigFileUrlWithUtf8UserInformation_KeepsTheUrl(bool isWindows)
    {
        CommandLineOptions options = ParseConfigFile("url = \"http://é:€@127.0.0.1/a\"\n", isWindows);

        Assert.AreEqual("http://é:€@127.0.0.1/a", options.Urls.Single());
    }

    [TestMethod]
    public void Parse_CommandLineUrlWithUserInformationOnWindows_KeepsTheUrl()
    {
        CommandLineParseResult result = CommandLineParser.Parse(["http://é@h/"], _ => true, ConsolePasswordPrompt.ForProcessConsole, new RecordingDataFileReader(), true);

        Assert.AreEqual("http://é@h/", result.Options!.Urls.Single());
    }

    private static CommandLineOptions ParseConfigFile(string text, bool isWindows)
    {
        RecordingDataFileReader reader = new();
        reader.Files["k.txt"] = Encoding.UTF8.GetBytes(text);

        CommandLineParseResult result = CommandLineParser.Parse(["-K", "k.txt"], _ => true, ConsolePasswordPrompt.ForProcessConsole, reader, isWindows);
        Assert.IsNull(result.Refusal);
        return result.Options!;
    }
}
