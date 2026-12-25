using System.Text;
using Curl.Authentication;
using Curl.Core;
using Curl.Engine;
using Curl.Original.Protocol.Http;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins STD-612 (BL-7176): off Windows <c>--skip-existing</c> follows a symbolic link, as curl 8.24.0's <c>stat</c>
/// does, so a link whose target is missing, or that loops, does not skip the download. The link is a regular file in
/// a temporary directory whose target the test gives, so the tests run without creating links, but for the last.
/// </summary>
[TestClass]
public sealed class FitnessStd612Tests
{
    private const string Url = "http://127.0.0.1:18612/a";

    private readonly string folder = Directory.CreateTempSubdirectory().FullName;

    private string Link => Path.Combine(folder, "link");

    [TestInitialize]
    public void CreateLink() => File.WriteAllText(Link, string.Empty);

    [TestCleanup]
    public void DeleteFolder() => Directory.Delete(folder, recursive: true);

    [TestMethod]
    public void Exists_LinkToAMissingTarget_IsFalse() =>
        Assert.IsFalse(PathsFollowing(_ => new FileInfo(Path.Combine(folder, "target"))).Exists(Link));

    [TestMethod]
    public void Exists_LinkThatLoops_IsFalse() =>
        Assert.IsFalse(PathsFollowing(_ => throw new IOException("loop")).Exists(Link));

    [TestMethod]
    public void Exists_LinkToAFileOrADirectory_IsTrue()
    {
        Assert.IsTrue(PathsFollowing(_ => new FileInfo(Link)).Exists(Link));
        Assert.IsTrue(PathsFollowing(_ => new DirectoryInfo(folder)).Exists(Link));
    }

    [TestMethod]
    public void Exists_NotALink_IsTrue() => Assert.IsTrue(PathsFollowing(_ => null).Exists(Link));

    [TestMethod]
    public void FinalLinkTarget_AFileThatIsNoLink_IsNull() => Assert.IsNull(PhysicalOutputPaths.FinalLinkTarget(Link));

    [TestMethod]
    public void TryCreateDirectory_LinkToAMissingTarget_CountsAsThere()
    {
        PhysicalOutputPaths paths = PathsFollowing(_ => new FileInfo(Path.Combine(folder, "target")));

        Assert.IsTrue(paths.TryCreateDirectory(Link, out _));
    }

    [TestMethod]
    public async Task RunAsync_SkipExistingOverALinkToAMissingTarget_SendsTheRequest()
    {
        InMemoryFileSystem files = new();
        ScriptedConnector server = new([Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 5\r\n\r\nhello")]);
        HttpProtocolHandler http = new(server, new BasicAndBearerAuthenticator(CredentialEncoding.CommandLineText));
        CurlCommandRunner runner = new(
            _ => new TransferDispatch(new ProtocolDispatcher([http])),
            files,
            files,
            new MemoryStream(),
            new MemoryStream(),
            new MemoryStream(),
            false,
            outputPaths: PathsFollowing(_ => new FileInfo(Path.Combine(folder, "target"))));

        int exitCode = await runner.RunAsync(["-sS", "--skip-existing", "-o", Link, Url]);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("hello", Encoding.ASCII.GetString(files.Written[Link].ToArray()));
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public void Exists_RealDanglingLinkOffWindows_IsFalse()
    {
        string link = Path.Combine(folder, "dangling");
        File.CreateSymbolicLink(link, Path.Combine(folder, "target"));

        Assert.IsFalse(new PhysicalOutputPaths().Exists(link));
    }

    private static PhysicalOutputPaths PathsFollowing(Func<string, FileSystemInfo?> followLink) =>
        new(isRegularFile: null, CRuntimeErrorNumbers.Linux, followLink: followLink);
}
