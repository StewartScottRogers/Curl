using Curl.Original.Protocol.Ssh.Fakes;
using Curl.Original.Protocol.Ssh.Sftp;
using Curl.Protocol.Abstractions;
using Curl.Ssh.Fakes;

namespace Curl.Original.Protocol.Ssh;

/// <summary>Pins the SFTP and SCP upload behaviour of fitness finding STD-577 (BL-7054).</summary>
public sealed partial class SshProtocolHandlerTests
{
    [TestMethod]
    [DataRow(true, false, true, true, DisplayName = "-B converts off Windows")]
    [DataRow(true, false, false, false, DisplayName = "-B does not convert on Windows")]
    [DataRow(false, true, false, true, DisplayName = "--crlf converts anywhere")]
    public void From_UseAsciiOrCrlf_ConvertsAsThePlatformsCurlDoes(bool useAscii, bool crlf, bool convertsAsciiUploads, bool expected)
    {
        TransferContext context = new() { Url = CurlUrl.Parse("sftp://h/x"), Output = Stream.Null, UseAscii = useAscii, ConvertLineEndings = crlf };

        Assert.AreEqual(expected, SftpUploadOptions.From(context, convertsAsciiUploads).ConvertLineEndings);
    }

    [TestMethod]
    [DataRow("sftp://files.example/up")]
    [DataRow("scp://files.example/up")]
    public async Task ExecuteAsync_Upload_CountsTheUploadedBytesAsTheRequestSize(string url)
    {
        InMemorySshServer server = ServerWithAFile();
        TransferContext context = new() { Url = CurlUrl.Parse(url), Output = new MemoryStream(), Upload = new MemoryStream(Hello), Credentials = new System.Net.NetworkCredential(User, Password) };

        TransferResult result = await Handler(server).ExecuteAsync(context);
        await server.WhenSessionsEndAsync();

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(Hello.Length, result.Report!.RequestSize, "%{size_request}");
    }

    [TestMethod]
    public async Task ExecuteAsync_ScpUploadUnderUseAscii_FailsWithExit25()
    {
        InMemorySshServer server = ServerWithAFile();
        TransferContext context = new() { Url = CurlUrl.Parse("scp://files.example/up"), Output = new MemoryStream(), Upload = new MemoryStream(Hello), Credentials = new System.Net.NetworkCredential(User, Password), UseAscii = true };

        TransferResult result = await Handler(server).ExecuteAsync(context);
        await server.WhenSessionsEndAsync();

        Assert.AreEqual(CurlExitCode.UploadFailed, result.ExitCode);
        Assert.AreEqual("SCP cannot do CRLF conversions on upload", result.ErrorMessage);
        Assert.IsFalse(server.Files.ContainsKey("/up"));
    }

    [TestMethod]
    public async Task ExecuteAsync_PublicKeyGiven_NamesItBeforeThePrivateKey()
    {
        TranscriptTransferEvents events = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("sftp://files.example/f"),
            Output = new MemoryStream(),
            Events = events,
            Ssh = new SshOptions { PublicKeyPath = "pub", PrivateKeyPath = "key" },
        };
        InMemorySshServer server = ServerWithAFile();

        await Handler(server).ExecuteAsync(context);
        await server.WhenSessionsEndAsync();

        Assert.AreEqual("* SSH: public key file 'pub'", events.Transcript[0]);
        Assert.AreEqual("* SSH: private key file 'key'", events.Transcript[1]);
    }
}
