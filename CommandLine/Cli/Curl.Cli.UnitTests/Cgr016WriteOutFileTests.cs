namespace Curl.Cli;

/// <summary>
/// Pins CGR-016 part 6 (BL-3862): curl 8.18.0 on Linux and the Schannel curl on Windows both write
/// <c>-w @fmt</c>, where <c>fmt</c> holds the bytes 41 FE 42, as 41 FE 42. The parse keeps the byte that is
/// not valid UTF-8 as its <see cref="InvalidUtf8ByteEscape"/> surrogate on every platform (ADR-1542), which the
/// write-out renderer writes as the byte (BL-3852), rather than U+FFFD, which it would write as EF BF BD.
/// </summary>
[TestClass]
public sealed class Cgr016WriteOutFileTests
{
    private const string Url = "http://127.0.0.1/a";

    private static readonly byte[] TemplateBytes = [0x41, 0xFE, 0x42];

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Parse_WriteOutFileWithInvalidByte_KeepsTheByteAsItsEscape(bool isWindows)
    {
        CommandLineOptions options = Parse(isWindows);

        Assert.AreEqual("A\uDCFEB", options.WriteOut);
    }

    [TestMethod]
    public void WriteOutFileTemplate_EndingInALoneLeadByte_KeepsTheInvalidByteAsItsEscape()
    {
        Assert.AreEqual("A\uDCFEB\uDC81", CommandLineOptionTable.WriteOutFileTemplate([0x41, 0xFE, 0x42, 0x81]));
    }

    [TestMethod]
    public void WriteOutFileTemplate_NullBytes_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => CommandLineOptionTable.WriteOutFileTemplate(null!));

    private static CommandLineOptions Parse(bool isWindows)
    {
        RecordingDataFileReader reader = new();
        reader.Files["fmt"] = TemplateBytes;
        return CommandLineParser.Parse(["-w", "@fmt", Url], _ => true, ConsolePasswordPrompt.ForProcessConsole, reader, isWindows).Options!;
    }
}
