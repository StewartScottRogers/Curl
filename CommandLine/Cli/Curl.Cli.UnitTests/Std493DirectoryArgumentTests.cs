using Curl.Protocol.Abstractions;

namespace Curl.Cli;

/// <summary>
/// STD-493 of the outside fitness review (BL-6909): on Linux and macOS curl 8.24.0 opens a directory named by
/// <c>-K dir</c>, <c>-H @dir</c> or <c>--proxy-header @dir</c> and reads nothing from it, so the transfer goes on, and
/// refuses <c>--variable v@dir</c> with only the read-error line and the try-help line (measured with curlimages/curl
/// 8.24.0 on 2026-12-19). curl's Windows build cannot open a directory and keeps its <c>Failed to open</c> and
/// <c>cannot read config</c> lines. Each test passes the platform to the parser, so both answers are pinned on every host.
/// </summary>
[TestClass]
public sealed class Std493DirectoryArgumentTests
{
    private const string Url = "http://127.0.0.1/a";
    private const string TryHelpLine = "curl: try 'curl --help' or 'curl --manual' for more information";

    [TestMethod]
    [DataRow("-K")]
    [DataRow("--config")]
    public void Parse_ConfigDirectoryOffWindows_ReadsItAsEmptyAndGoesOn(string option)
    {
        using ScratchDirectory scratch = new();

        CommandLineParseResult result = Parse([option, scratch.Path, Url], isWindows: false);

        Assert.IsNull(result.Refusal);
        CollectionAssert.AreEqual(new[] { Url }, result.Options!.Urls.ToArray());
    }

    [TestMethod]
    public void Parse_ConfigDirectoryOnWindows_IsRefusedAsUnreadableConfig()
    {
        using ScratchDirectory scratch = new();

        CommandLineParseResult result = Parse(["-K", scratch.Path, Url], isWindows: true);

        Assert.AreEqual(CurlExitCode.ReadError, result.Refusal!.ExitCode);
        Assert.StartsWith("curl: cannot read config from ", result.Refusal.StandardErrorLines[0]);
        Assert.AreEqual("curl: option -K: error encountered when reading a file", result.Refusal.StandardErrorLines[^2]);
    }

    [TestMethod]
    [DataRow("-H")]
    [DataRow("--proxy-header")]
    public void Parse_HeaderDirectoryOffWindows_AddsNoHeaderAndGoesOn(string option)
    {
        using ScratchDirectory scratch = new();

        CommandLineParseResult result = Parse([option, "@" + scratch.Path, Url], isWindows: false);

        Assert.IsNull(result.Refusal);
        Assert.IsEmpty(result.Options!.Headers);
    }

    [TestMethod]
    public void Parse_HeaderDirectoryOnWindows_IsRefusedWithTheFailedToOpenLine()
    {
        using ScratchDirectory scratch = new();

        CommandLineParseResult result = Parse(["-H", "@" + scratch.Path, Url], isWindows: true);

        Assert.AreEqual(CurlExitCode.ReadError, result.Refusal!.ExitCode);
        Assert.StartsWith("curl: Failed to open ", result.Refusal.StandardErrorLines[0]);
        Assert.AreEqual("curl: option -H: error encountered when reading a file", result.Refusal.StandardErrorLines[^2]);
    }

    [TestMethod]
    [DataRow("--variable")]
    [DataRow("--expand-url")]
    public void Parse_VariableDirectoryOffWindows_IsRefusedWithoutTheFailedToOpenLine(string option)
    {
        using ScratchDirectory scratch = new();
        string[] arguments = option == "--variable"
            ? ["--variable", "v@" + scratch.Path, Url]
            : ["--variable", "v@" + scratch.Path, "--expand-url", Url];

        CommandLineParseResult result = Parse(arguments, isWindows: false);

        Assert.AreEqual(CurlExitCode.ReadError, result.Refusal!.ExitCode);
        CollectionAssert.AreEqual(
            new[] { "curl: option --variable: error encountered when reading a file", TryHelpLine },
            result.Refusal.StandardErrorLines.ToArray());
    }

    [TestMethod]
    public void Parse_VariableDirectoryOnWindows_IsRefusedWithThePermissionDeniedLine()
    {
        using ScratchDirectory scratch = new();

        CommandLineParseResult result = Parse(["--variable", "v@" + scratch.Path, Url], isWindows: true);

        // curl wraps the Failed to open message at 79 columns, so where it breaks depends on the scratch path's length:
        // the message is put back together from its lines before the reason is checked.
        Assert.AreEqual(CurlExitCode.ReadError, result.Refusal!.ExitCode);
        string failedToOpen = string.Concat(result.Refusal.StandardErrorLines.Take(result.Refusal.StandardErrorLines.Count - 2).Select(line => line["curl: ".Length..]));
        Assert.AreEqual($"Failed to open {scratch.Path}: Permission denied", failedToOpen);
        Assert.AreEqual("curl: option --variable: error encountered when reading a file", result.Refusal.StandardErrorLines[^2]);
    }

    private static CommandLineParseResult Parse(string[] arguments, bool isWindows) =>
        CommandLineParser.Parse(arguments, Path.Exists, new EmptyPasswordPrompt(), DiskDataFileReader.ForPlatform(isWindows), isWindows);

    private sealed class ScratchDirectory : IDisposable
    {
        public string Path { get; } = Directory.CreateDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "std493-" + Guid.NewGuid().ToString("N"))).FullName;

        public void Dispose() => Directory.Delete(Path);
    }
}
