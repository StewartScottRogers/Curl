using System.Text;

namespace Curl.Cli;

/// <summary>
/// Pins how <c>-w</c> reads its template (CGR-015 part 4, BL-3841): the renderer writes <c>-w</c> as UTF-8 on
/// every platform, since Windows' curl is a Unicode build (ADR-1542), so a <c>-w @file</c> template, a <c>-w</c>
/// in a UTF-8 config file and a typed <c>-w</c> are all read as UTF-8 and their bytes come out unchanged.
/// </summary>
[TestClass]
public sealed class WriteOutFileWireTextTests
{
    private const string Url = "file:///nonexist";
    private static readonly byte[] Utf8Template = Encoding.UTF8.GetBytes("[é]");

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Parse_WriteOutFile_ReadsTheFileAsUtf8(bool isWindows)
    {
        RecordingDataFileReader reader = new();
        reader.Files["wo.txt"] = Utf8Template;

        CommandLineParseResult result = CommandLineParser.Parse(["-w", "@wo.txt", Url], _ => true, new UnexpectedPasswordPrompt(), reader, isWindows);

        Assert.AreEqual("[é]", result.Options!.WriteOut);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Parse_WriteOutArgument_KeepsTheTextAsTyped(bool isWindows)
    {
        CommandLineParseResult result = CommandLineParser.Parse(["-w", "[é]", Url], _ => true, new UnexpectedPasswordPrompt(), new RecordingDataFileReader(), isWindows);

        Assert.AreEqual("[é]", result.Options!.WriteOut);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Parse_WriteOutInUtf8ConfigFile_ReadsItAsUtf8(bool isWindows)
    {
        RecordingDataFileReader reader = new();
        reader.Files["config.txt"] = [.. "-w \""u8, .. Utf8Template, (byte)'"', (byte)'\n'];

        CommandLineParseResult result = CommandLineParser.Parse(["-K", "config.txt", Url], _ => true, new UnexpectedPasswordPrompt(), reader, isWindows);

        Assert.AreEqual("[é]", result.Options!.WriteOut);
    }

    private sealed class UnexpectedPasswordPrompt : IPasswordPrompt
    {
        public string ReadPassword(string prompt) => throw new AssertFailedException("No password prompt was expected.");
    }
}
