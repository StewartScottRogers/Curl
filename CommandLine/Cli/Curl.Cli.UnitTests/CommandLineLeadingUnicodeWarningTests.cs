using System.Text;
using Curl.Testing;

namespace Curl.Cli;

/// <summary>
/// Pins curl 8.21.0's warning about an option value that starts with a character in U+2000-U+203F
/// (BL-1224): its OpenSSL build on Linux and macOS, reading arguments as UTF-8, prints
/// <c>Warning: The argument '&lt;value&gt;' starts with a Unicode character. Maybe ASCII was intended?</c>
/// (wrapped at 79 columns) before using the value as given (<c>has_leading_unicode</c> and
/// <c>getparameter</c> in <c>src/tool_getparam.c</c>), and so does Windows' own curl 8.23.0, a Unicode build
/// (measured 2026-12-04 with <c>-H "“x: y"</c>, ADR-1542). Both platforms are tested on every platform through
/// the parser's <c>isWindows</c> switch.
/// </summary>
[TestClass]
public sealed class CommandLineLeadingUnicodeWarningTests
{
    private const string Url = "file:///nonexist";

    private const string EnDashX = "–x";

    private const string LeftQuoteHeader = "“X: y";

    private const string LeftSingleQuoteData = "‘a";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private static IReadOnlyList<string> WarningFor(string value) =>
    [
        $"Warning: The argument '{value}' starts with a Unicode character. Maybe ASCII was ",
        "Warning: intended?",
    ];

    [TestMethod]
    public void OutputValueStartingWithEnDashIsWarnedAboutOffWindowsAndStillNamesTheFile()
    {
        CommandLineParseResult result = Parse(["-o", EnDashX, Url], isWindows: false);

        AssertAcceptedWithWarnings(result, WarningFor(EnDashX));
        Diagnostics.Assert("output files", CommandLineParseDiagnostics.QuoteEach([EnDashX]), CommandLineParseDiagnostics.QuoteEach(result.Options?.OutputFiles ?? []));
        Assert.IsTrue(result.IsAccepted);
        CollectionAssert.AreEqual(WarningFor(EnDashX).ToList(), result.WarningLines.ToList());
        CollectionAssert.AreEqual(new[] { EnDashX }, result.Options.OutputFiles.ToList());
    }

    [TestMethod]
    public void HeaderValueStartingWithLeftDoubleQuoteIsWarnedAboutOffWindowsAndStillSent()
    {
        CommandLineParseResult result = Parse(["-H", LeftQuoteHeader, Url], isWindows: false);

        AssertAcceptedWithWarnings(
            result,
            [
                $"Warning: The argument '{LeftQuoteHeader}' starts with a Unicode character. Maybe ASCII ",
                "Warning: was intended?",
            ]);
        Diagnostics.Assert("headers", CommandLineParseDiagnostics.QuoteEach([LeftQuoteHeader]), CommandLineParseDiagnostics.QuoteEach(result.Options?.Headers ?? []));
        Assert.IsTrue(result.IsAccepted);
        // Three bytes longer than the en dash value in UTF-8, so curl's 79-column wrap cuts one word earlier.
        CollectionAssert.AreEqual(
            new[]
            {
                $"Warning: The argument '{LeftQuoteHeader}' starts with a Unicode character. Maybe ASCII ",
                "Warning: was intended?",
            },
            result.WarningLines.ToList());
        CollectionAssert.AreEqual(new[] { LeftQuoteHeader }, result.Options.Headers.ToList());
    }

    [TestMethod]
    public void DataValueStartingWithLeftSingleQuoteIsWarnedAboutOffWindowsAndStillPosted()
    {
        CommandLineParseResult result = Parse(["--data", LeftSingleQuoteData, Url], isWindows: false);

        AssertAcceptedWithWarnings(result, WarningFor(LeftSingleQuoteData));
        if (result.Options?.PostData is { } postData)
        {
            Diagnostics.Bytes("post data", postData.ToArray());
        }

        Diagnostics.Assert("post data", LeftSingleQuoteData, result.Options?.PostData is { } data ? Encoding.UTF8.GetString(data.Span) : null);
        Assert.IsTrue(result.IsAccepted);
        CollectionAssert.AreEqual(WarningFor(LeftSingleQuoteData).ToList(), result.WarningLines.ToList());
        Assert.AreEqual(LeftSingleQuoteData, Encoding.UTF8.GetString(result.Options.PostData!.Value.Span));
    }

    [TestMethod]
    public void AttachedLongValueStartingWithEnDashIsWarnedAboutOffWindows()
    {
        CommandLineParseResult result = Parse(["--output=" + EnDashX, Url], isWindows: false);

        AssertAcceptedWithWarnings(result, WarningFor(EnDashX));
        Assert.IsTrue(result.IsAccepted);
        CollectionAssert.AreEqual(WarningFor(EnDashX).ToList(), result.WarningLines.ToList());
    }

    [TestMethod]
    [DataRow("῿x", DisplayName = "U+1FFF, just below the range")]
    [DataRow("⁀x", DisplayName = "U+2040, just above the range")]
    [DataRow("x–", DisplayName = "en dash after the first character")]
    [DataRow("out", DisplayName = "plain ASCII")]
    public void OutputValueNotStartingInTheRangeIsNotWarnedAboutOffWindows(string value)
    {
        CommandLineParseResult result = Parse(["-o", value, Url], isWindows: false);

        AssertAcceptedWithWarnings(result, []);
        Assert.IsTrue(result.IsAccepted);
        Assert.IsEmpty(result.WarningLines);
    }

    [TestMethod]
    [DataRow(" x", DisplayName = "U+2000, the first in the range")]
    [DataRow("‿x", DisplayName = "U+203F, the last in the range")]
    public void OutputValueStartingAtEitherEndOfTheRangeIsWarnedAboutOffWindows(string value)
    {
        CommandLineParseResult result = Parse(["-o", value, Url], isWindows: false);

        Diagnostics.Assert("accepted", true, result.IsAccepted);
        Diagnostics.Assert(
            "first warning line",
            $"Warning: The argument '{value}' starts with a Unicode character. Maybe ASCII was ",
            result.WarningLines.Count > 0 ? result.WarningLines[0] : null);
        Assert.IsTrue(result.IsAccepted);
        Assert.AreEqual($"Warning: The argument '{value}' starts with a Unicode character. Maybe ASCII was ", result.WarningLines[0]);
    }

    [TestMethod]
    public void PositionalUrlStartingWithEnDashIsNotWarnedAboutOffWindows()
    {
        CommandLineParseResult result = Parse(["–" + Url], isWindows: false);

        AssertAcceptedWithWarnings(result, []);
        Assert.IsTrue(result.IsAccepted);
        Assert.IsEmpty(result.WarningLines);
    }

    [TestMethod]
    public void DeprecatedValueOptionStartingWithEnDashGetsOnlyItsDeprecationWarningOffWindows()
    {
        CommandLineParseResult result = Parse(["--egd-file", EnDashX, Url], isWindows: false);

        AssertAcceptedWithWarnings(result, ["Warning: --egd-file is deprecated and has no function anymore"]);
        Assert.IsTrue(result.IsAccepted);
        CollectionAssert.AreEqual(new[] { "Warning: --egd-file is deprecated and has no function anymore" }, result.WarningLines.ToList());
    }

    [TestMethod]
    [DataRow("-o", EnDashX)]
    [DataRow("-H", LeftQuoteHeader)]
    [DataRow("--data", LeftSingleQuoteData)]
    public void ValueStartingInTheRangeIsWarnedAboutOnWindows(string option, string value)
    {
        CommandLineParseResult result = Parse([option, value, Url], isWindows: true);

        IReadOnlyList<string> offWindows = Parse([option, value, Url], isWindows: false).WarningLines;

        AssertAcceptedWithWarnings(result, offWindows);
        Assert.IsTrue(result.IsAccepted);
        Assert.IsNotEmpty(offWindows);
        CollectionAssert.AreEqual(offWindows.ToList(), result.WarningLines.ToList());
    }

    [TestMethod]
    public void SilentBeforeTheOptionHidesTheWarningOffWindows()
    {
        CommandLineParseResult result = Parse(["-s", "-o", EnDashX, Url], isWindows: false);

        AssertAcceptedWithWarnings(result, []);
        Assert.IsTrue(result.IsAccepted);
        Assert.IsEmpty(result.WarningLines);
    }

    [TestMethod]
    public void SilentAfterTheOptionKeepsTheWarningOffWindows()
    {
        CommandLineParseResult result = Parse(["-o", EnDashX, "-s", Url], isWindows: false);

        AssertAcceptedWithWarnings(result, WarningFor(EnDashX));
        Assert.IsTrue(result.IsAccepted);
        CollectionAssert.AreEqual(WarningFor(EnDashX).ToList(), result.WarningLines.ToList());
    }

    [TestMethod]
    public void ConfigFileHeaderValueStartingWithLeftDoubleQuoteIsWarnedAboutOnWindows()
    {
        // Measured with real curl 8.21.0 (Windows, Schannel, 2026-10-04): a -K file's lines are UTF-8 bytes
        // on every platform, so its Windows build warns about them as its other builds do (upstream test 470).
        CommandLineParseResult result = ParseConfigFile("-H “host:fake”\n", silentFirst: false);

        AssertAcceptedWithWarnings(
            result,
            [
                "Warning: The argument '“host:fake”' starts with a Unicode character. Maybe ",
                "Warning: ASCII was intended?",
            ]);
        Assert.IsTrue(result.IsAccepted);
        CollectionAssert.AreEqual(
            new[]
            {
                "Warning: The argument '“host:fake”' starts with a Unicode character. Maybe ",
                "Warning: ASCII was intended?",
            },
            result.WarningLines.ToList());
        Assert.HasCount(1, result.Options.Headers);
    }

    [TestMethod]
    public void ConfigFileHeaderUserAgentAndRefererGoOutAsTheFileUtf8BytesOnWindows()
    {
        // A -K file's “quoted” values are sent as their UTF-8 bytes E2 80 9C ... E2 80 9D (upstream test 470),
        // which the request side's UTF-8 gives back on every platform (ADR-1542).
        CommandLineParseResult result = ParseConfigFile("-H \"X-A: “quoted”\"\nuser-agent = “agent”\nreferer = “ref”\n", silentFirst: false);

        Diagnostics.Assert("headers", CommandLineParseDiagnostics.QuoteEach(["X-A: “quoted”"]), CommandLineParseDiagnostics.QuoteEach(result.Options?.Headers ?? []));
        CollectionAssert.AreEqual(new[] { "X-A: “quoted”" }, result.Options!.Headers.ToList());
        Assert.AreEqual("“agent”", result.Options.UserAgent);
        Assert.AreEqual("“ref”", result.Options.Referer);
        CollectionAssert.AreEqual(
            new[]
            {
                "Warning: The argument '“agent”' starts with a Unicode character. Maybe ",
                "Warning: ASCII was intended?",
                "Warning: The argument '“ref”' starts with a Unicode character. Maybe ASCII ",
                "Warning: was intended?",
            },
            result.WarningLines.ToList());
    }

    [TestMethod]
    public void ConfigFileNotInUtf8GoesOutAsItsOwnBytesWithNoWarningOnWindows()
    {
        // A -K file holding "-H <93>host:fake<94>", not valid UTF-8, sends the header as 93 ... 94 and warns
        // about nothing (BL-1973, upstream test470): each byte UTF-8 cannot read is kept as its escape.
        byte[] header = [0x93, .. "host:fake"u8, 0x94];
        byte[] userAgent = [0x93, .. "agent"u8, 0x94];
        CommandLineParseResult result = ParseConfigFileBytes([.. "-H "u8, .. header, .. "\nuser-agent = "u8, .. userAgent, (byte)'\n']);
        string[] sent = [.. result.Options!.Headers.Select(InvalidUtf8ByteEscape.Encoding.GetBytes).Select(Convert.ToHexString)];
        string sentUserAgent = Convert.ToHexString(InvalidUtf8ByteEscape.Encoding.GetBytes(result.Options.UserAgent!));

        Diagnostics.Assert("header bytes", Convert.ToHexString(header), string.Join(",", sent));
        Diagnostics.Assert("user-agent bytes", Convert.ToHexString(userAgent), sentUserAgent);
        CollectionAssert.AreEqual(new[] { Convert.ToHexString(header) }, sent);
        Assert.AreEqual(Convert.ToHexString(userAgent), sentUserAgent);
        Assert.IsEmpty(result.WarningLines);
    }

    [TestMethod]
    public void CommandLineHeaderAndUserAgentAreHeldUnchangedOnWindows()
    {
        CommandLineParseResult result = Parse(["-H", "X-A: “quoted”", "-A", "x“agent”", Url], isWindows: true);

        Diagnostics.Assert("headers", CommandLineParseDiagnostics.QuoteEach(["X-A: “quoted”"]), CommandLineParseDiagnostics.QuoteEach(result.Options?.Headers ?? []));
        CollectionAssert.AreEqual(new[] { "X-A: “quoted”" }, result.Options!.Headers.ToList());
        Assert.AreEqual("x“agent”", result.Options.UserAgent);
    }

    [TestMethod]
    public void ConfigFileHeaderIsHeldUnchangedOffWindows()
    {
        RecordingDataFileReader reader = new();
        reader.Files["config.txt"] = Encoding.UTF8.GetBytes("-H \"X-A: “quoted”\"\n");
        Diagnostics.ArrangeArguments(["-K", "config.txt", Url]);

        CommandLineParseResult result = CommandLineParser.Parse(["-K", "config.txt", Url], _ => true, new UnexpectedPasswordPrompt(), reader, isWindows: false);
        Diagnostics.ActParse(result);

        Diagnostics.Assert("headers", CommandLineParseDiagnostics.QuoteEach(["X-A: “quoted”"]), CommandLineParseDiagnostics.QuoteEach(result.Options?.Headers ?? []));
        CollectionAssert.AreEqual(new[] { "X-A: “quoted”" }, result.Options!.Headers.ToList());
    }

    [TestMethod]
    public void CommandLineHeaderValueStartingWithLeftDoubleQuoteIsWarnedAboutOnWindows()
    {
        CommandLineParseResult result = Parse(["-H", "“host:fake”", Url], isWindows: true);
        string[] expected =
        [
            "Warning: The argument '“host:fake”' starts with a Unicode character. Maybe ",
            "Warning: ASCII was intended?",
        ];

        AssertAcceptedWithWarnings(result, expected);
        Assert.IsTrue(result.IsAccepted);
        CollectionAssert.AreEqual(expected, result.WarningLines.ToList());
    }

    [TestMethod]
    public void SilentBeforeTheConfigFileHidesItsWarningOnWindows()
    {
        CommandLineParseResult result = ParseConfigFile("-H “host:fake”\n", silentFirst: true);

        AssertAcceptedWithWarnings(result, []);
        Assert.IsTrue(result.IsAccepted);
        Assert.IsEmpty(result.WarningLines);
    }

    [TestMethod]
    public void ExpandedDataLedByVariableFileBytesStartingWithLeftDoubleQuoteIsWarnedAboutOnWindows()
    {
        // Upstream test268, measured with curl 8.21.0 (Schannel, Windows) on 2026-10-08: the file's
        // E2 80 9C bytes lead the expanded value, so the warning names it although typed arguments never warn.
        CommandLineParseResult result = ParseWithVariableFile(["--variable", "hello@junk", "--expand-data", "{{hello:json}}", Url]);

        AssertAcceptedWithWarnings(result, WarningFor("“"));
        Diagnostics.Bytes("post data", result.Options?.PostData?.ToArray() ?? []);
        Assert.IsTrue(result.IsAccepted);
        CollectionAssert.AreEqual(WarningFor("“").ToList(), result.WarningLines.ToList());
        CollectionAssert.AreEqual(new byte[] { 0xE2, 0x80, 0x9C }, result.Options.PostData!.Value.ToArray());
    }

    [TestMethod]
    public void ExpandedDataLedByAsciiIsNotWarnedAboutOnWindows()
    {
        CommandLineParseResult result = ParseWithVariableFile(["--variable", "hello@junk", "--expand-data", "x{{hello}}", Url]);

        AssertAcceptedWithWarnings(result, []);
        Assert.IsTrue(result.IsAccepted);
        Assert.IsEmpty(result.WarningLines);
    }

    [TestMethod]
    public void ValueAfterAnExpandedValueLedByVariableBytesIsWarnedAboutTooOnWindows()
    {
        CommandLineParseResult result = ParseWithVariableFile(["--variable", "hello@junk", "--expand-data", "{{hello}}", "-H", LeftQuoteHeader, Url]);
        string[] expected = [.. WarningFor("“"), .. Parse(["-H", LeftQuoteHeader, Url], isWindows: false).WarningLines];

        AssertAcceptedWithWarnings(result, expected);
        Assert.IsTrue(result.IsAccepted);
        CollectionAssert.AreEqual(expected, result.WarningLines.ToList());
    }

    private void AssertAcceptedWithWarnings(CommandLineParseResult result, IReadOnlyList<string> warningLines)
    {
        Diagnostics.Assert("accepted", true, result.IsAccepted);
        Diagnostics.Assert("warning lines", CommandLineParseDiagnostics.QuoteEach(warningLines), CommandLineParseDiagnostics.QuoteEach(result.WarningLines));
    }

    private CommandLineParseResult Parse(IReadOnlyList<string> arguments, bool isWindows)
    {
        Diagnostics.ArrangeArguments(arguments);
        Diagnostics.Arrange("parse as Windows", isWindows);
        CommandLineParseResult result = CommandLineParser.Parse(arguments, _ => true, new UnexpectedPasswordPrompt(), new RecordingDataFileReader(), isWindows);
        Diagnostics.ActParse(result);
        return result;
    }

    /// <summary>Parses as the Windows build, with the file <c>junk</c> holding U+201C as UTF-8, as upstream test268 writes it.</summary>
    private CommandLineParseResult ParseWithVariableFile(IReadOnlyList<string> arguments)
    {
        RecordingDataFileReader reader = new();
        reader.Files["junk"] = [0xE2, 0x80, 0x9C];
        Diagnostics.Bytes("file junk", reader.Files["junk"]);
        Diagnostics.ArrangeArguments(arguments);
        Diagnostics.Arrange("parse as Windows", true);
        CommandLineParseResult result = CommandLineParser.Parse(arguments, _ => true, new UnexpectedPasswordPrompt(), reader, isWindows: true);
        Diagnostics.ActParse(result);
        return result;
    }

    private CommandLineParseResult ParseConfigFileBytes(byte[] contents)
    {
        RecordingDataFileReader reader = new();
        reader.Files["config.txt"] = contents;
        Diagnostics.Bytes("config file config.txt", contents);
        Diagnostics.ArrangeArguments(["-K", "config.txt", Url]);
        CommandLineParseResult result = CommandLineParser.Parse(["-K", "config.txt", Url], _ => true, new UnexpectedPasswordPrompt(), reader, isWindows: true);
        Diagnostics.ActParse(result);
        return result;
    }

    private CommandLineParseResult ParseConfigFile(string contents, bool silentFirst)
    {
        RecordingDataFileReader reader = new();
        reader.Files["config.txt"] = Encoding.UTF8.GetBytes(contents);
        string[] arguments = silentFirst ? ["-s", "-K", "config.txt", Url] : ["-K", "config.txt", Url];
        Diagnostics.Bytes("config file config.txt", reader.Files["config.txt"]);
        Diagnostics.ArrangeArguments(arguments);
        Diagnostics.Arrange("parse as Windows", true);
        CommandLineParseResult result = CommandLineParser.Parse(arguments, _ => true, new UnexpectedPasswordPrompt(), reader, isWindows: true);
        Diagnostics.ActParse(result);
        return result;
    }

    private sealed class UnexpectedPasswordPrompt : IPasswordPrompt
    {
        public string ReadPassword(string prompt) => throw new AssertFailedException("No password prompt was expected.");
    }
}
