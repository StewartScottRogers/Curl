using Curl.Extension.Abstractions.Programs;

namespace Curl.Extended.Protocol.McpClient.Stdio;

/// <summary>Checks that a server named without a path never comes from the current directory (EXT-345, ADR-2052).</summary>
[TestClass]
public sealed class McpServerProcessStarterPathTests
{
    [TestMethod]
    public void FindStartInfo_NameOnPath_StartsItByItsFullPath()
    {
        ProgramPathSearch search = new("/planted-nothing:/usr/bin", pathExtensions: null, isWindows: false, path => path == "/usr/bin/whoami");

        var startInfo = new McpServerProcessStarter(search).FindStartInfo("whoami", ["-a"], pipesStandardError: false);

        Assert.AreEqual("/usr/bin/whoami", startInfo.FileName);
        CollectionAssert.AreEqual(new[] { "-a" }, startInfo.ArgumentList.ToArray());
    }

    // Given the bare name, Process would look in the current directory and, on Windows, in System32, which holds whoami.exe.
    [TestMethod]
    public void Start_NameNoPathDirectoryHolds_StartsNothing()
    {
        ProgramPathSearch search = new(path: ".", pathExtensions: null, OperatingSystem.IsWindows(), _ => true);

        var failure = Assert.ThrowsExactly<InvalidOperationException>(() => new McpServerProcessStarter(search).Start("whoami", [], pipesStandardError: false));

        Assert.AreEqual("no directory in PATH holds a program of that name", failure.Message);
    }

    // cmd.exe would run the rest of the argument as a command: the name alone does not say a batch file answers to it.
    [TestMethod]
    public void FindStartInfo_NameFoundAsABatchFile_RefusesAnUnsafeArgumentAndQuotesASafeOne()
    {
        McpServerProcessStarter starter = new(new ProgramPathSearch(@"C:\nodejs", pathExtensions: null, isWindows: true, path => path == @"C:\nodejs\npx.cmd"));

        Assert.ThrowsExactly<InvalidOperationException>(() => starter.FindStartInfo("npx", ["a&calc"], pipesStandardError: false));
        var startInfo = starter.FindStartInfo("npx", ["--no-install", "a=b"], pipesStandardError: false);

        Assert.AreEqual(@"C:\nodejs\npx.cmd", startInfo.FileName);
        Assert.AreEqual("\"--no-install\" \"a=b\"", startInfo.Arguments);
    }
}
