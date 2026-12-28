using Curl.Protocol.Abstractions;

namespace Curl.Conformance;

/// <summary>A perl-script case run against a source tree lacking the files its script reads is skipped, not failed (GF-0125).</summary>
[TestClass]
public sealed class UpstreamMissingSourceFileSkipTests
{
    [TestMethod]
    [DataRow("test1119.pl", "%SRCDIR/.. ../include/curl")]
    [DataRow("test1135.pl", "%SRCDIR/..")]
    [DataRow("test1139.pl", "%SRCDIR/.. %PWD/..")]
    [DataRow("test1165.pl", "%SRCDIR/..")]
    [DataRow("test1167.pl", "%SRCDIR/..")]
    [DataRow("test1177.pl", "%PWD/../docs/libcurl/curl_version_info.3 %SRCDIR/../include/curl/curl.h %SRCDIR/../lib/version.c")]
    [DataRow("test1222.pl", "%SRCDIR/.. %PWD/..")]
    [DataRow("test1276.pl", "%SRCDIR/..")]
    [DataRow("test1477.pl", "%SRCDIR/.. %PWD/..")]
    [DataRow("test1486.pl", "%SRCDIR")]
    [DataRow("test1544.pl", "%SRCDIR/..")]
    [DataRow("test745.pl", "%SRCDIR/..")]
    [DataRow("managen", "-d %LOGDIR -I %SRCDIR/../include mainpage option1.md")]
    public async Task Run_SourceTreeLacksTheFilesTheScriptReads_IsSkippedNamingTheFile(string script, string arguments)
    {
        string scriptPath = script == "managen" ? "%SRCDIR/../scripts/managen" : $"%SRCDIR/{script}";

        UpstreamCaseOutcome outcome = await RunCaseAsync($"{scriptPath} {arguments}", UpstreamPerlCommandScripts.All);

        Assert.AreEqual(UpstreamCaseOutcomeKind.Skipped, outcome.Kind, outcome.Detail);
        StringAssert.StartsWith(outcome.Detail, "the upstream source tree lacks a file the perl script reads: ");
    }

    [TestMethod]
    public async Task Run_Test1707WithoutTheManualOrTheOptionList_IsSkippedNamingTheManual()
    {
        DirectoryInfo tree = Directory.CreateTempSubdirectory("curl1707-skip-");
        try
        {
            Dictionary<string, Func<UpstreamCurlInvocation, Func<UpstreamCurlInvocation, Task<int>>, Task<int>>> scripts =
                new() { [UpstreamTest1707Script.ScriptName] = new UpstreamTest1707Script(tree.FullName).RunAsync };

            UpstreamCaseOutcome outcome = await RunCaseAsync("%SRCDIR/test1707.pl %CURL --insecure ../docs/cmdline-opts/curl.txt", scripts);

            Assert.AreEqual(UpstreamCaseOutcomeKind.Skipped, outcome.Kind, outcome.Detail);
            StringAssert.Contains(outcome.Detail, "curl.txt");
        }
        finally
        {
            tree.Delete(recursive: true);
        }
    }

    [TestMethod]
    public async Task Run_ScriptThrowsSomethingElse_StillFails()
    {
        Dictionary<string, Func<UpstreamCurlInvocation, Func<UpstreamCurlInvocation, Task<int>>, Task<int>>> scripts =
            new() { ["test745.pl"] = (_, _) => throw new InvalidOperationException("boom") };

        UpstreamCaseOutcome outcome = await RunCaseAsync("%SRCDIR/test745.pl %SRCDIR/..", scripts);

        Assert.AreEqual(UpstreamCaseOutcomeKind.Failed, outcome.Kind, outcome.Detail);
    }

    private static async Task<UpstreamCaseOutcome> RunCaseAsync(
        string command,
        IReadOnlyDictionary<string, Func<UpstreamCurlInvocation, Func<UpstreamCurlInvocation, Task<int>>, Task<int>>> scripts)
    {
        // Upstream's commands name these folders unquoted, so they cannot sit under a temp folder with a blank in its path.
        DirectoryInfo root = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "log", $"missing-source-{Guid.NewGuid():N}"));
        try
        {
            string tests = Path.Combine(root.FullName, "tests");
            string log = Path.Combine(root.FullName, "log");
            Directory.CreateDirectory(tests);
            Directory.CreateDirectory(log);
            byte[] testFile = System.Text.Encoding.Latin1.GetBytes($"<testcase>\n<client>\n<name>\nmissing source\n</name>\n<command type=\"perl\">\n{command}\n</command>\n</client>\n</testcase>\n");
            UpstreamCaseRunner runner = new(UpstreamConformanceTests.RunCurlAsync, UpstreamCurlPlatform.Windows, TimeProvider.System, TimeSpan.FromSeconds(60), perlCommandScripts: scripts);

            return await runner.RunAsync(1, testFile, log, sourceDirectory: tests);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
