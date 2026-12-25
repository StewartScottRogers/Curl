using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Cli;

/// <summary>
/// Pins <c>--ntlm</c>, <c>--proxy-ntlm</c> and <c>--no-proxy-ntlm</c> as curl 8.24.0 answers them (ADR-1641, BL-6742):
/// it dropped NTLM but kept the options, so <c>src/tool_getparam.c</c> refuses each with exit 2 and
/// <c>curl: option --ntlm: the installed libcurl version does not support this</c>, while <c>--no-ntlm</c> is
/// accepted and <c>--ntlm-wb</c> stays a deprecated option with no function. Curl refuses them unless the parse reads as
/// an NTLM build (<see cref="CommandLineOptions.ActsAsNtlmBuild"/>), which only the NTLM extension and tests ask for.
/// </summary>
[TestClass]
public sealed class NtlmRefusalTests
{
    private const string Url = "http://127.0.0.1:20000/";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("--ntlm", false)]
    [DataRow("--ntlm", true)]
    [DataRow("--proxy-ntlm", false)]
    [DataRow("--proxy-ntlm", true)]
    [DataRow("--no-proxy-ntlm", false)]
    [DataRow("--no-proxy-ntlm", true)]
    public void Parse_NtlmOptionWithoutNtlm_IsRefusedAsNotSupported(string option, bool isWindows)
    {
        string[] arguments = [option, "-u", "a:b", Url];
        Diagnostics.Arrange("is windows", isWindows);
        Diagnostics.ArrangeArguments(arguments);
        string refusal = $"curl: option {option}: the installed libcurl version does not support this";

        CommandLineParseResult result = CommandLineParser.Parse(arguments, _ => true, new EmptyPasswordPrompt(), new RecordingDataFileReader(), isWindows);

        Diagnostics.ActParse(result);
        Diagnostics.AssertRefusal(result, CurlExitCode.FailedInit, [refusal, CommandLineRefusal.TryHelpLine]);
        Assert.IsFalse(result.IsAccepted);
        Assert.AreEqual(CurlExitCode.FailedInit, result.Refusal.ExitCode);
        CollectionAssert.AreEqual(new[] { refusal, CommandLineRefusal.TryHelpLine }, result.Refusal.StandardErrorLines.ToArray());
    }

    [TestMethod]
    [DataRow("--no-ntlm")]
    [DataRow("--ntlm-wb")]
    [DataRow("--no-ntlm-wb")]
    public void Parse_OptionCurl824StillAccepts_IsAcceptedAndLeavesBasic(string option)
    {
        string[] arguments = [option, Url];
        Diagnostics.ArrangeArguments(arguments);

        CommandLineParseResult result = CommandLineParser.Parse(arguments, _ => true, new EmptyPasswordPrompt(), new RecordingDataFileReader(), isWindows: false);

        Diagnostics.ActParse(result);
        Assert.IsTrue(result.IsAccepted);
        Assert.AreEqual(HttpAuthSchemes.Basic, result.Options.AuthSchemes);
    }

    [TestMethod]
    public void Parse_NtlmOptionsOnAnNtlmBuild_AreAccepted()
    {
        string[] arguments = ["--ntlm", "--proxy-ntlm", "--no-proxy-ntlm", "-u", "a:b", Url];
        Diagnostics.ArrangeArguments(arguments);

        CommandLineParseResult result = NtlmBuildParser.Parse(arguments);

        Diagnostics.ActParse(result);
        Assert.IsTrue(result.IsAccepted);
        Assert.IsTrue(result.Options.ActsAsNtlmBuild);
        Assert.AreEqual(HttpAuthSchemes.Ntlm, result.Options.AuthSchemes);
    }

    [TestMethod]
    [DataRow("ntlm")]
    [DataRow("proxy-ntlm")]
    public void AiHelp_NtlmSection_SaysTheOptionIsRefusedWithExit2(string longName)
    {
        Assert.IsTrue(CurlAiHelpText.TryGetMarkdown("all", out string help));
        int start = help.IndexOf($"## --{longName}\n", StringComparison.Ordinal);
        int end = help.IndexOf("\n## ", start + 1, StringComparison.Ordinal);
        string section = help[start..(end < 0 ? help.Length : end)];

        Diagnostics.Assert("section says it is refused", true, section.Contains("dropped NTLM", StringComparison.Ordinal));
        StringAssert.Contains(section, "- NTLM is an extension (`ntlm`, see `--ai-help extensions`): by default the option works, sending NTLM Type 1 then Type 3 on the same connection; with `CURL_EXTENSIONS=0` it is refused on every platform with exit 2 (`the installed libcurl version does not support this`), as curl 8.24.0 dropped NTLM and keeps the option only to refuse it.");
    }

    [TestMethod]
    public void VersionText_Features_NameNoNtlmOnAnyPlatform()
    {
        string[] featureLines = [CurlVersionText.FeaturesLine, CurlVersionText.WindowsFeaturesLine];

        foreach (string line in featureLines)
        {
            Diagnostics.Assert("line names NTLM", false, line.Split(' ').Contains("NTLM"));
            Assert.IsFalse(line.Split(' ').Contains("NTLM"));
        }
    }
}
