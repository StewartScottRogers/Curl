using System.Text;
using Curl.Authentication;
using Curl.Core;
using Curl.Engine;
using Curl.Original.Protocol.Http;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins STD-605 (BL-7153): under <c>-O -J</c> a file already there under the name a redirect's <c>Location</c> gives is
/// kept, and the transfer ends with exit 23. Measured with curl 8.24.0 on Windows and Linux on 2026-12-23.
/// </summary>
[TestClass]
public sealed class FitnessStd605Tests
{
    private const string Url = "http://127.0.0.1:18605/r";

    private const string Redirected = "HTTP/1.1 302 Found\r\nLocation: /d/n.txt\r\nContent-Length: 0\r\n\r\n";

    private const string Found = "HTTP/1.1 200 OK\r\nContent-Length: 4\r\n\r\n";

    private const string Empty = "HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n";

    private const string Taken = "Warning: Failed to open the file n.txt: File exists";

    private const string BodyRefused = "curl: (23) client returned ERROR on write of 4 bytes";

    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    private readonly InMemoryFileSystem files = new();

    private string ErrorLines => Encoding.UTF8.GetString(standardError.ToArray()).ReplaceLineEndings("\n").Trim();

    private string WrittenNames => string.Join(", ", files.Written.Keys.Order(StringComparer.Ordinal));

    [TestMethod]
    [DataRow("-LOJ")]
    [DataRow("-iLOJ")]
    public async Task RunAsync_FileOfTheRedirectsNameExists_KeepsItAndEndsWithExit23(string flags)
    {
        files.ExistingPaths.Add("n.txt");

        int exitCode = await RunAsync([Redirected, Found + "new\n"], flags);

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual(string.Empty, WrittenNames);
        Assert.AreEqual(Taken + "\n" + BodyRefused, ErrorLines);
    }

    [TestMethod]
    [DataRow("-LOJ")]
    [DataRow("-iLOJ")]
    public async Task RunAsync_FileOfTheRedirectsNameExistsAndTheBodyIsEmpty_EndsWithExit23(string flags)
    {
        files.ExistingPaths.Add("n.txt");

        int exitCode = await RunAsync([Redirected, Empty], flags);

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual(string.Empty, WrittenNames);
        Assert.AreEqual(Taken, ErrorLines);
    }

    [TestMethod]
    public async Task RunAsync_RedirectNotFollowedAndItsFileExists_EndsWithExit23()
    {
        files.ExistingPaths.Add("n.txt");

        int exitCode = await RunAsync(["HTTP/1.1 302 Found\r\nLocation: /d/n.txt\r\nContent-Length: 4\r\n\r\nold\n"], "-OJ");

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual(string.Empty, WrittenNames);
    }

    [TestMethod]
    public async Task RunAsync_FileOfTheRedirectsNameExistsUnderClobber_ReplacesIt()
    {
        files.ExistingPaths.Add("n.txt");

        int exitCode = await RunAsync([Redirected, Found + "new\n"], "-LOJ", "--clobber");

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("new\n", Written("n.txt"));
    }

    [TestMethod]
    public async Task RunAsync_FileOfTheRedirectsNameExistsUnderNoClobber_WritesTheNextFreeName()
    {
        files.ExistingPaths.Add("n.txt");

        int exitCode = await RunAsync([Redirected, Found + "new\n"], "-LOJ", "--no-clobber");

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("n-1.txt", WrittenNames);
    }

    [TestMethod]
    [DataRow(Found, "new\n")]
    [DataRow(Empty, "")]
    public async Task RunAsync_IncludedHeadsOfARedirect_AreWrittenBeforeTheBodyUnderTheRedirectsName(string head, string body)
    {
        int exitCode = await RunAsync([Redirected, head + body], "-iLOJ");

        Assert.AreEqual(0, exitCode, ErrorLines);
        Assert.AreEqual("n.txt", WrittenNames);
        Assert.AreEqual(Redirected + head + body, Written("n.txt"));
    }

    [TestMethod]
    public async Task RunAsync_IncludedHeadOfATransferThatFailsBeforeItsBody_LeavesNoFile()
    {
        int exitCode = await RunAsync(["HTTP/1.1 404 No\r\nContent-Length: 3\r\n\r\nno\n"], "-fiOJ");

        Assert.AreEqual(22, exitCode);
        Assert.AreEqual(string.Empty, WrittenNames);
    }

    [TestMethod]
    public async Task RunAsync_LocationNamesAFileWhenAResumeHasOpenedTheOutput_EndsWithExit23()
    {
        int exitCode = await RunAsync([Redirected, Found + "new\n"], "-LOJ", "-C", "2");

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual("curl: (23) client returned ERROR on write of 20 bytes", ErrorLines);
    }

    [TestMethod]
    public async Task EndAttemptAsync_RetriedAttemptWithoutABody_LeavesTheFileOpenForTheNextLocationToFind()
    {
        DeferredOutputFileStream output = new(files, "u.txt", FileWriteMode.Truncate);

        TransferResult ended = await output.EndAttemptAsync(TransferResult.Success(0));
        bool createdEmpty = output.CreatedEmptyAfterTransfer;
        _ = output.SettleRetriedAttempt(ended);

        Assert.IsTrue(ended.IsSuccess);
        Assert.IsTrue(createdEmpty);
        Assert.IsTrue(output.OpenedForTheTransfer);
    }

    [TestMethod]
    public async Task EndAttemptAsync_AttemptWhoseBodyCouldNotBeWritten_LeavesTheResultToTheRetry()
    {
        files.ExistingPaths.Add("n.txt");
        DeferredOutputFileStream output = new(files, "u.txt", FileWriteMode.Truncate);
        output.TakeRemoteName("n.txt");
        await Assert.ThrowsExactlyAsync<IOException>(async () => await output.WriteAsync("new\n"u8.ToArray()));
        TransferResult attempt = TransferResult.Success(0);

        TransferResult ended = await output.EndAttemptAsync(attempt);

        Assert.AreSame(attempt, ended);
        Assert.IsFalse(output.EmptyFileCreationFailed);
        Assert.AreEqual(4, output.FailedWriteLength);
    }

    private string Written(string path) => Encoding.Latin1.GetString(files.Written[path].ToArray());

    private Task<int> RunAsync(string[] responses, params string[] options)
    {
        ScriptedConnector server = new(responses.Select(Encoding.Latin1.GetBytes));
        HttpProtocolHandler http = new(server, new BasicAndBearerAuthenticator(CredentialEncoding.CommandLineText));
        return new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([http])),
                files,
                files,
                standardOutput,
                standardError,
                new MemoryStream(),
                false,
                outputPaths: files)
            .RunAsync(["--no-progress-meter", .. options, Url]);
    }
}
