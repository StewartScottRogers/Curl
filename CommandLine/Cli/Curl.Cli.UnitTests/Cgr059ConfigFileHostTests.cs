using System.Text;

namespace Curl.Cli;

/// <summary>
/// Pins CGR-059 for a config file (BL-3956) as ADR-1542 settles it: a host written unescaped as <c>ü</c> in a
/// UTF-8 <c>-K</c> file keeps its text on every platform, since Windows' own curl is a Unicode build, and a host
/// typed in an argument is left as typed.
/// </summary>
[TestClass]
public sealed class Cgr059ConfigFileHostTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Parse_ConfigFileUrlWithUtf8Host_KeepsTheUrl(bool isWindows)
    {
        CommandLineOptions options = ParseConfigFile("url = \"http://ü.example/é\"\n", isWindows);

        Assert.AreEqual("http://ü.example/é", options.Urls.Single());
    }

    [TestMethod]
    public void Parse_CommandLineUrlWithNonAsciiHostOnWindows_KeepsTheUrl()
    {
        CommandLineParseResult result = CommandLineParser.Parse(["http://ü.example/a"], _ => true, ConsolePasswordPrompt.ForProcessConsole, new RecordingDataFileReader(), true);

        Assert.AreEqual("http://ü.example/a", result.Options!.Urls.Single());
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
