using System.Text;

namespace Curl.Cli;

/// <summary>
/// CGR-114 (BL-3900) as ADR-1542 settles it: a UTF-8 config file's <c>output</c> value and an <c>-o</c>
/// argument both name the file in Unicode on every platform, since Windows' own curl is a Unicode build.
/// </summary>
[TestClass]
public sealed class Cgr114FileNameTests
{
    private const string Url = "http://127.0.0.1/bin";
    private static readonly byte[] Utf8Name = Encoding.UTF8.GetBytes("café.bin");

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Parse_OutputInUtf8ConfigFile_KeepsTheUtf8Name(bool isWindows)
    {
        RecordingDataFileReader reader = new();
        reader.Files["c.cfg"] = [.. "output = \""u8, .. Utf8Name, (byte)'"', (byte)'\n'];

        CommandLineParseResult result = CommandLineParser.Parse(["-K", "c.cfg", Url], _ => true, new RefusingPasswordPrompt(), reader, isWindows);

        Assert.AreEqual("café.bin", result.Options!.UrlOutputs[0].FileName);
    }

    [TestMethod]
    public void Parse_OutputArgumentOnWindows_KeepsTheNameAsGiven()
    {
        CommandLineParseResult result = CommandLineParser.Parse(["-o", "日本.txt", Url], _ => true, new RefusingPasswordPrompt(), new RecordingDataFileReader(), isWindows: true);

        Assert.AreEqual("日本.txt", result.Options!.UrlOutputs[0].FileName);
    }

    private sealed class RefusingPasswordPrompt : IPasswordPrompt
    {
        public string ReadPassword(string prompt) => throw new AssertFailedException("No password prompt was expected.");
    }
}
