using System.Text;
using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Extension.Composition;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins <c>--extended-help</c>, that the bare <c>--extensions</c> and the former <c>--extensions-help</c> are unknown, and <c>--ai-help extensions</c> end to end (ADR-1008): <see cref="ExtensionListing"/>'s
/// lines and Markdown on standard output, with extensions on and with <c>CURL_EXTENSIONS=0</c>, no transfer and exit 0.
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerExtensionsTests
{
    private readonly MemoryStream standardOutput = new();
    private readonly MemoryStream standardError = new();
    private readonly InMemoryFileSystem fileSystem = new();
    private readonly RecordingProtocolHandler file = RecordingProtocolHandler.WritingPath("file");

    [TestMethod]
    public async Task RunAsync_ExtendedHelp_PrintsTheListingAndTransfersNothing()
    {
        Func<string, string?> environment = _ => null;

        int exitCode = await RunAsync(["--extended-help", "file:///x"], environment);

        Assert.AreEqual(0, exitCode);
        string listing = string.Concat(ExtensionListing.Lines(environment).Select(line => line + Environment.NewLine));
        StringAssert.StartsWith(StandardOutputText(), listing);
        StringAssert.Contains(StandardOutputText(), "Options: --log-level <level>, --log-file <file>.");
        Assert.AreEqual(0, standardError.Length);
        Assert.IsEmpty(file.Contexts);
    }

    [TestMethod]
    [DataRow("--extended-help")]
    [DataRow("--ai-help")]
    [DataRow("--log-level")]
    [DataRow("--log-file")]
    [DataRow("--no-log-file")]
    [DataRow("--expand-log-file")]
    public async Task RunAsync_PortOnlyOptionWithExtensionsOff_FailsAsAnUnknownOption(string option)
    {
        int exitCode = await RunAsync([option, "warning", "file:///x"], name => name == "CURL_EXTENSIONS" ? "0" : null);

        Assert.AreEqual(2, exitCode);
        Assert.AreEqual(0, standardOutput.Length);
        StringAssert.Contains(Encoding.UTF8.GetString(standardError.ToArray()), $"option {option}: is unknown");
        Assert.IsEmpty(file.Contexts);
    }

    [TestMethod]
    public async Task RunAsync_HelpWithExtensionsOff_LeavesOutTheAiHelpLineAndRow()
    {
        Func<string, string?> off = name => name == "CURL_EXTENSIONS" ? "0" : null;

        foreach (string subject in new[] { string.Empty, "all", "curl" })
        {
            standardOutput.SetLength(0);
            string[] arguments = subject.Length == 0 ? ["--help"] : ["--help", subject];
            Assert.AreEqual(0, await RunAsync(arguments, off));
            Assert.DoesNotContain("ai-help", StandardOutputText());
        }

        standardOutput.SetLength(0);
        standardError.SetLength(0);
        Assert.AreEqual(0, await RunAsync(["--help", "--ai-help"], off));
        Assert.AreEqual(0, standardOutput.Length);
        Assert.AreNotEqual(0, standardError.Length);
    }

    [TestMethod]
    [DataRow("--extensions")]
    [DataRow("--extensions-help")]
    public async Task RunAsync_FormerExtensionsOptionName_FailsAsAnUnknownOption(string formerName)
    {
        int exitCode = await RunAsync([formerName, "file:///x"], _ => null);

        Assert.AreEqual(2, exitCode);
        Assert.AreEqual(0, standardOutput.Length);
        StringAssert.Contains(Encoding.UTF8.GetString(standardError.ToArray()), formerName);
        Assert.IsEmpty(file.Contexts);
    }

    [TestMethod]
    [DataRow("extensions")]
    [DataRow("EXTENSIONS")]
    public async Task RunAsync_AiHelpExtensions_PrintsTheExtensionsMarkdown(string subject)
    {
        Func<string, string?> environment = _ => null;

        int exitCode = await RunAsync(["--ai-help", subject], environment);

        Assert.AreEqual(0, exitCode);
        StringAssert.StartsWith(StandardOutputText(), ExtensionListing.Markdown(environment));
        StringAssert.Contains(StandardOutputText(), "## diagnostic-log");
        Assert.IsEmpty(file.Contexts);
    }

    [TestMethod]
    public async Task RunAsync_ProtoNamingAnExtendedScheme_IsAcceptedWithExtensionsOnAndRefusedWithThemOff()
    {
        int on = await RunAsync(["-sS", "--proto", "=smb", "file:///x"], _ => null);

        Assert.AreEqual(1, on);
        StringAssert.Contains(Encoding.UTF8.GetString(standardError.ToArray()), "Protocol \"file\" is disabled");

        standardError.SetLength(0);
        int off = await RunAsync(["-sS", "--proto", "=smb", "file:///x"], name => name == "CURL_EXTENSIONS" ? "0" : null);

        Assert.AreEqual(2, off);
        StringAssert.Contains(Encoding.UTF8.GetString(standardError.ToArray()), "curl: unrecognized protocol 'smb'");
    }

    [TestMethod]
    public async Task RunAsync_AiHelpIndex_ListsTheExtensionsSubject()
    {
        await RunAsync(["--ai-help"], _ => null);

        StringAssert.Contains(StandardOutputText(), "Run `curl --ai-help extensions`");
    }

    private Task<int> RunAsync(IReadOnlyList<string> arguments, Func<string, string?> environment) =>
        new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([file])),
                fileSystem,
                fileSystem,
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: false,
                terminalColumns: TerminalColumns.Default,
                readEnvironmentVariable: environment)
            .RunAsync(arguments);

    private string StandardOutputText() => Encoding.UTF8.GetString(standardOutput.ToArray());
}
