using Curl.Protocol.Abstractions;

namespace Curl.Cli;

/// <summary>
/// Pins fitness finding STD-374 (BL-6561): <c>--cacert</c> naming a dangling symbolic link is refused as
/// "does not exist" (exit 2), as curl does, because a link counts as existing only when its target does.
/// </summary>
[TestClass]
public sealed class FitnessStd374Tests
{
    private static string NewTemporaryFile()
    {
        string path = Path.Combine(Path.GetTempPath(), "std374-" + Guid.NewGuid().ToString("N"));
        File.WriteAllText(path, "x");
        return path;
    }

    [TestMethod]
    public void FinalLinkTargetOnDisk_PlainFile_IsNull()
    {
        string path = NewTemporaryFile();
        try
        {
            Assert.IsNull(CommandLineParser.FinalLinkTargetOnDisk(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void PathExistsFollowingLinks_MissingPath_IsFalse()
    {
        bool exists = CommandLineParser.PathExistsFollowingLinks(Path.Combine(Path.GetTempPath(), "std374-" + Guid.NewGuid().ToString("N")), _ => null);

        Assert.IsFalse(exists);
    }

    [TestMethod]
    public void PathExistsFollowingLinks_PlainFile_IsTrue()
    {
        string path = NewTemporaryFile();
        try
        {
            Assert.IsTrue(CommandLineParser.PathExistsFollowingLinks(path, _ => null));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void PathExistsFollowingLinks_LinkToExistingTarget_IsTrue()
    {
        string path = NewTemporaryFile();
        try
        {
            Assert.IsTrue(CommandLineParser.PathExistsFollowingLinks(path, _ => new FileInfo(path)));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void PathExistsFollowingLinks_LinkToMissingTarget_IsFalse()
    {
        string path = NewTemporaryFile();
        try
        {
            Assert.IsFalse(CommandLineParser.PathExistsFollowingLinks(path, _ => new FileInfo(path + ".gone")));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void PathExistsFollowingLinks_LinkLoop_IsFalse()
    {
        string path = NewTemporaryFile();
        try
        {
            Assert.IsFalse(CommandLineParser.PathExistsFollowingLinks(path, _ => throw new IOException("too many levels of symbolic links")));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public void Parse_CacertNamingADanglingSymbolicLink_SaysDoesNotExistAndExitsWithFailedInit()
    {
        string directory = Path.Combine(Path.GetTempPath(), "std374-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string link = Path.Combine(directory, "dangle.pem");
            File.CreateSymbolicLink(link, Path.Combine(directory, "nonexistent", "x.pem"));

            CommandLineParseResult result = CommandLineParser.Parse(["-sS", "--cacert", link, "https://localhost:42443/"]);

            Assert.IsFalse(result.IsAccepted);
            Assert.AreEqual(CurlExitCode.FailedInit, result.Refusal!.ExitCode);
            // curl wraps the first line at 79 columns, and a Linux temporary path is long enough to wrap it,
            // so the message is read back from its wrapped lines.
            string[] lines = [.. result.Refusal.StandardErrorLines];
            string message = string.Concat(lines[..^2].Select(line => line["curl: ".Length..]));
            Assert.AreEqual($"The file '{link}' provided to --cacert does not exist", message);
            Assert.AreEqual("curl: option --cacert: is badly used here", lines[^2]);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
