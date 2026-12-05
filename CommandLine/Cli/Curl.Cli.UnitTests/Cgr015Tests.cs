using System.Text;

namespace Curl.Cli;

/// <summary>
/// Pins CGR-015 part 2 (BL-3844) as ADR-1542 settles it: a <c>-d</c>, <c>--json</c>, <c>--data-urlencode</c>
/// or <c>--url-query</c> value goes out as UTF-8 on every platform, since Windows' own curl 8.23.0 is a
/// Unicode build (<c>-d "v=日本"</c> posts <c>e6 97 a5 e6 9c ac</c>, measured 2026-12-04).
/// </summary>
[TestClass]
public sealed class Cgr015Tests
{
    private const string Url = "http://127.0.0.1/a";

    [TestMethod]
    [DataRow("-d", true)]
    [DataRow("--data", true)]
    [DataRow("--data-ascii", true)]
    [DataRow("--data-binary", true)]
    [DataRow("--data-raw", true)]
    [DataRow("--json", true)]
    [DataRow("-d", false)]
    public void Parse_DataOfEAcute_PostsUtf8(string option, bool isWindows)
    {
        CommandLineOptions options = Parse([option, "é", Url], isWindows);

        CollectionAssert.AreEqual(new byte[] { 0xC3, 0xA9 }, options.PostData!.Value.ToArray());
    }

    [TestMethod]
    public void Parse_DataOutsideAnyAnsiCodePageOnWindows_PostsUtf8()
    {
        CommandLineOptions options = Parse(["-d", "v=日本", Url], true);

        CollectionAssert.AreEqual(new byte[] { 0x76, 0x3D, 0xE6, 0x97, 0xA5, 0xE6, 0x9C, 0xAC }, options.PostData!.Value.ToArray());
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Parse_DataUrlencodeAndUrlQueryOfEAcute_EscapeUtf8(bool isWindows)
    {
        CommandLineOptions options = Parse(["--data-urlencode", "x=é", "--url-query", "q=é", Url], isWindows);

        Assert.AreEqual("x=%C3%A9", Encoding.ASCII.GetString(options.PostData!.Value.Span));
        Assert.AreEqual("q=%C3%A9", options.UrlQuery);
    }

    private static CommandLineOptions Parse(string[] arguments, bool isWindows)
    {
        CommandLineParseResult result = CommandLineParser.Parse(arguments, _ => true, new EmptyPasswordPrompt(), new RecordingDataFileReader(), isWindows);
        Assert.IsNull(result.Refusal);
        return result.Options!;
    }
}
