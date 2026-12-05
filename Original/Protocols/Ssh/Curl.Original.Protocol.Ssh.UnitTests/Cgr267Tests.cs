using System.Net;
using System.Text;
using Curl.Original.Protocol.Ssh.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ssh;

/// <summary>
/// Pins CGR-267 (BL-3796): an <c>sftp://</c> transfer reports the home directory
/// <c>REALPATH .</c> found as <see cref="TransferReport.FtpEntryPath" />, which is what
/// <c>%{ftp_entry_path}</c> prints in curl 8.22.0 - after an upload and after a failure
/// that follows <c>REALPATH .</c> too (STD-239, BL-6112).
/// </summary>
[TestClass]
public sealed class Cgr267Tests
{
    private const string User = "tester";

    private const string Password = "secret";

    [TestMethod]
    [DataRow("sftp://files.example/data/a", DisplayName = "download")]
    [DataRow("sftp://files.example/data/", DisplayName = "directory listing")]
    public async Task ExecuteAsync_SftpTransfer_ReportsTheHomeDirectoryAsFtpEntryPath(string url)
    {
        InMemorySshServer server = new(User, Password);
        server.Files["/data/a"] = "hello"u8.ToArray();

        TransferResult result = await RunAsync(server, url);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(InMemorySshServer.DefaultHomeDirectory, result.Report?.FtpEntryPath);
    }

    [TestMethod]
    [DataRow("sftp://files.example/data/new", DisplayName = "upload")]
    [DataRow("sftp://files.example/data/a", DisplayName = "overwriting upload")]
    public async Task ExecuteAsync_SftpUpload_ReportsTheHomeDirectoryAsFtpEntryPath(string url)
    {
        InMemorySshServer server = new(User, Password);
        server.Files["/data/a"] = "hello"u8.ToArray();

        TransferResult result = await RunAsync(server, url, upload: new MemoryStream("sent"u8.ToArray()));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(4, result.Report?.UploadSize);
        Assert.AreEqual(InMemorySshServer.DefaultHomeDirectory, result.Report?.FtpEntryPath);
    }

    [TestMethod]
    public async Task ExecuteAsync_SftpDownloadOfAMissingFile_ReportsTheHomeDirectoryAsFtpEntryPath()
    {
        InMemorySshServer server = new(User, Password);

        TransferResult result = await RunAsync(server, "sftp://files.example/data/nope");

        Assert.AreEqual(CurlExitCode.RemoteFileNotFound, result.ExitCode);
        Assert.AreEqual(InMemorySshServer.DefaultHomeDirectory, result.Report?.FtpEntryPath);
    }

    [TestMethod]
    public async Task ExecuteAsync_SftpUploadWithAnUnknownQuoteCommand_ReportsTheHomeDirectoryAsFtpEntryPath()
    {
        InMemorySshServer server = new(User, Password);

        TransferResult result = await RunAsync(server, "sftp://files.example/data/new", new MemoryStream(), "bogus");

        Assert.AreEqual(CurlExitCode.QuoteError, result.ExitCode);
        Assert.AreEqual(InMemorySshServer.DefaultHomeDirectory, result.Report?.FtpEntryPath);
    }

    private static async Task<TransferResult> RunAsync(InMemorySshServer server, string url, Stream? upload = null, params string[] quotes)
    {
        SshProtocolHandler handler = new(
            server,
            new InMemoryKeyFileSystem(new Dictionary<string, string>()),
            SshAlgorithmPreferences.OpenSslReference,
            Encoding.UTF8,
            new SystemSshRandomSource(),
            new SystemSshEphemeralKeySource(),
            Environment.GetEnvironmentVariable,
            new UnreachableSshAgent());
        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential(User, Password),
            Upload = upload,
            QuoteCommands = quotes,
        });
        await server.WhenSessionsEndAsync();
        return result;
    }
}
