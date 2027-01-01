using Curl.Extension.Abstractions.Programs;

namespace Curl.Extension.OsCredentialStore.UnitTests;

/// <summary>Checks that a tool named without a path never comes from the current directory (EXT-345, ADR-2052).</summary>
[TestClass]
public sealed class ProcessCommandRunnerTests
{
    // Given the bare name, Process would look in the current directory and, on Windows, in System32, which holds whoami.exe.
    [TestMethod]
    public async Task RunAsync_ToolNoPathDirectoryHolds_StartsNothingAndReadsAsExit127()
    {
        ProcessCommandRunner runner = new(new ProgramPathSearch(".", null, OperatingSystem.IsWindows(), _ => true));

        var output = await runner.RunAsync("whoami", [], CancellationToken.None);

        Assert.AreEqual(127, output.ExitCode);
        Assert.AreEqual(string.Empty, output.StandardOutput);
        Assert.AreEqual("no directory in PATH holds whoami", output.StandardError);
    }
}
