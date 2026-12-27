using Curl.Protocol.Abstractions;

namespace Curl.Cli;

/// <summary>
/// Pins fitness finding STD-374 (BL-6561, BL-6656): <c>--cacert</c>, <c>--crlfile</c>, <c>--proxy-cacert</c>, <c>--proxy-crlfile</c>, <c>--knownhosts</c> and <c>--netrc-file</c> naming a dangling symbolic link are refused as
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

    private static readonly string[] FileOptions = ["--cacert", "--crlfile", "--proxy-cacert", "--proxy-crlfile", "--knownhosts", "--netrc-file"];

    [TestMethod]
    public void LinkTargetOnDisk_PlainFile_IsNull()
    {
        string path = NewTemporaryFile();
        try
        {
            Assert.IsNull(CommandLineParser.LinkTargetOnDisk(path));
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
        string link = NewTemporaryFile();
        string target = NewTemporaryFile();
        try
        {
            Assert.IsTrue(CommandLineParser.PathExistsFollowingLinks(link, path => path == link ? target : null));
        }
        finally
        {
            File.Delete(link);
            File.Delete(target);
        }
    }

    [TestMethod]
    public void PathExistsFollowingLinks_LinkToRelativeExistingTarget_IsTrue()
    {
        string link = NewTemporaryFile();
        string target = NewTemporaryFile();
        try
        {
            Assert.IsTrue(CommandLineParser.PathExistsFollowingLinks(link, path => path == link ? Path.GetFileName(target) : null));
        }
        finally
        {
            File.Delete(link);
            File.Delete(target);
        }
    }

    [TestMethod]
    public void PathExistsFollowingLinks_LinkToMissingTarget_IsFalse()
    {
        string link = NewTemporaryFile();
        try
        {
            Assert.IsFalse(CommandLineParser.PathExistsFollowingLinks(link, path => path == link ? link + ".gone" : null));
        }
        finally
        {
            File.Delete(link);
        }
    }

    [TestMethod]
    public void PathExistsFollowingLinks_LinkLoop_IsFalse()
    {
        string link = NewTemporaryFile();
        try
        {
            Assert.IsFalse(CommandLineParser.PathExistsFollowingLinks(link, path => path));
        }
        finally
        {
            File.Delete(link);
        }
    }

    [TestMethod]
    public void Parse_EachFileOptionNamingALinkWhoseTargetIsMissing_SaysDoesNotExistAndExitsWithFailedInit()
    {
        string link = NewTemporaryFile();
        try
        {
            foreach (string option in FileOptions)
            {
                CommandLineParseResult result = CommandLineParser.Parse(
                    ["-sS", option, link, "https://localhost:42443/"],
                    path => CommandLineParser.PathExistsFollowingLinks(path, p => p == link ? link + ".gone" : null));

                AssertRefusedAsMissing(result, option, link);
            }
        }
        finally
        {
            File.Delete(link);
        }
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public void Parse_EachFileOptionNamingADanglingSymbolicLink_SaysDoesNotExistAndExitsWithFailedInit()
    {
        string directory = Path.Combine(Path.GetTempPath(), "std374-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string link = Path.Combine(directory, "dangle.pem");
            File.CreateSymbolicLink(link, Path.Combine(directory, "nonexistent", "x.pem"));
            string relativeLink = Path.Combine(directory, "relative.pem");
            File.CreateSymbolicLink(relativeLink, "nothere");

            foreach (string option in FileOptions)
            {
                AssertRefusedAsMissing(CommandLineParser.Parse(["-sS", option, link, "https://localhost:42443/"]), option, link);
                AssertRefusedAsMissing(CommandLineParser.Parse(["-sS", option, relativeLink, "https://localhost:42443/"]), option, relativeLink);
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public void Parse_CacertNamingASymbolicLinkToAnExistingFile_IsAccepted()
    {
        string target = NewTemporaryFile();
        string link = target + ".link";
        try
        {
            File.CreateSymbolicLink(link, target);

            Assert.IsTrue(CommandLineParser.Parse(["-sS", "--cacert", link, "https://localhost:42443/"]).IsAccepted);
        }
        finally
        {
            File.Delete(link);
            File.Delete(target);
        }
    }

    private static void AssertRefusedAsMissing(CommandLineParseResult result, string option, string file)
    {
        Assert.IsFalse(result.IsAccepted);
        Assert.AreEqual(CurlExitCode.FailedInit, result.Refusal!.ExitCode);
        // curl wraps the first line at 79 columns, and a temporary path is long enough to wrap it,
        // so the message is read back from its wrapped lines.
        string[] lines = [.. result.Refusal.StandardErrorLines];
        string message = string.Concat(lines[..^2].Select(line => line["curl: ".Length..]));
        Assert.AreEqual($"The file '{file}' provided to {option} does not exist", message);
        Assert.AreEqual($"curl: option {option}: is badly used here", lines[^2]);
    }
}
