using System.Text;

namespace Curl.Cli;

/// <summary>
/// Pins CGR-015 part 6 (BL-3848) as ADR-1542 settles it: <c>--variable</c> content expands as bytes, and typed
/// text and imported environment values are UTF-8 on every platform, since Windows' own curl is a Unicode build;
/// <c>--variable v@f.txt</c> posts the file's bytes unchanged.
/// </summary>
[TestClass]
public sealed class Cgr015VariableTests
{
    private const string Url = "http://127.0.0.1/a";

    private static readonly byte[] Utf8EAcute = [0xC3, 0xA9];

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Parse_TypedVariableOfEAcute_PostsUtf8(bool isWindows)
    {
        CommandLineOptions options = Parse(["--variable", "v=é", "--expand-data", "{{v}}", Url], isWindows, new RecordingDataFileReader());

        CollectionAssert.AreEqual(Utf8EAcute, options.PostData!.Value.ToArray());
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Parse_FileVariableOfUtf8EAcute_PostsTheFileBytesUnchanged(bool isWindows)
    {
        CommandLineOptions options = Parse(["--variable", "v@f.txt", "--expand-data", "{{v}}", Url], isWindows, FileReader());

        CollectionAssert.AreEqual(Utf8EAcute, options.PostData!.Value.ToArray());
    }

    [TestMethod]
    public void Parse_TypedTextAroundAReferenceOnWindows_PostsUtf8()
    {
        CommandLineOptions options = Parse(["--variable", "v=é", "--expand-data", "é{{v}}é", Url], true, new RecordingDataFileReader());

        CollectionAssert.AreEqual(Encoding.UTF8.GetBytes("ééé"), options.PostData!.Value.ToArray());
    }

    [TestMethod]
    public void Parse_TypedVariableInExpandedUrlQueryOnWindows_EscapesTheUtf8Bytes()
    {
        CommandLineOptions options = Parse(["--variable", "v=é", "--expand-url-query", "q={{v}}", Url], true, new RecordingDataFileReader());

        Assert.AreEqual("q=%C3%A9", options.UrlQuery);
    }

    [TestMethod]
    public void Parse_FileVariableInExpandedHeaderOnWindows_SendsTypedTextAndTheFileBytesAsUtf8()
    {
        CommandLineOptions options = Parse(["--variable", "v@f.txt", "--expand-header", "X-A: é{{v}}", Url], true, FileReader());

        Assert.AreEqual("X-A: éé", options.Headers.Single());
    }

    [TestMethod]
    public void Parse_FileVariableOfInvalidUtf8_PostsTheFileBytesUnchanged()
    {
        RecordingDataFileReader reader = new();
        reader.Files["f.txt"] = [0xFF];

        CommandLineOptions options = Parse(["--variable", "v@f.txt", "--expand-data", "{{v}}", Url], false, reader);

        CollectionAssert.AreEqual(new byte[] { 0xFF }, options.PostData!.Value.ToArray());
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Parse_ImportedVariableOfEAcute_PostsItInUtf8(bool isWindows)
    {
        CommandLineParseResult result = CommandLineParser.Parse(
            ["--variable", "%V", "--expand-data", "{{V}}", Url], _ => true, new EmptyPasswordPrompt(), new RecordingDataFileReader(), new DefaultConfigFileSearch(_ => null, false, null, null), isWindows, name => name == "V" ? "é" : null);

        CollectionAssert.AreEqual(Utf8EAcute, result.Options!.PostData!.Value.ToArray());
    }

    private static RecordingDataFileReader FileReader()
    {
        RecordingDataFileReader reader = new();
        reader.Files["f.txt"] = Utf8EAcute;
        return reader;
    }

    private static CommandLineOptions Parse(string[] arguments, bool isWindows, RecordingDataFileReader reader)
    {
        CommandLineParseResult result = CommandLineParser.Parse(arguments, _ => true, new EmptyPasswordPrompt(), reader, isWindows);
        Assert.IsNull(result.Refusal);
        return result.Options!;
    }
}
