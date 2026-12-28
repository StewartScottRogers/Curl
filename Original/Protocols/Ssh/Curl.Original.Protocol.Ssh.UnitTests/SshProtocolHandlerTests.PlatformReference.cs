using System.Net;
using System.Text;
using Curl.Original.Protocol.Ssh.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Ssh.Fakes;

namespace Curl.Original.Protocol.Ssh;

/// <summary>
/// Pins what curl 8.24.0 does with a CR LF known-hosts file on each platform (STD-577) and how its first <c>-v</c>
/// line names the default private key it found (STD-646), as ADR-2016 records.
/// </summary>
public sealed partial class SshProtocolHandlerTests
{
    [TestMethod]
    public async Task ExecuteAsync_CrLfKnownHostsReadInTextMode_AcceptsTheHostKey()
    {
        (TransferResult result, string lines) = await RunWithFilesAsync(CrLfKnownHosts, new SshOptions { KnownHostsPath = "kh" }, readsInTextMode: true);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        StringAssert.Contains(lines, "* SSH: knownhost entry matches host key");
    }

    [TestMethod]
    public async Task ExecuteAsync_CrLfKnownHostsReadAsBytes_RefusesTheHostKeyAndNamesTheKeyWithoutTheCr()
    {
        InMemorySshServer server = Server();
        (TransferResult result, string lines) = await RunWithFilesAsync(CrLfKnownHosts, new SshOptions { KnownHostsPath = "kh" }, readsInTextMode: false);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        StringAssert.Contains(lines, $"* SSH: host check 1, key: {Convert.ToBase64String(server.HostKeyBlob)} | * SSH: knownhost check failed");
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void ReadsKnownHostsInTextMode_OnWindows_IsTrue() => Assert.IsTrue(Handler(Server()).ReadsKnownHostsInTextMode);

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public void ReadsKnownHostsInTextMode_OffWindows_IsFalse() => Assert.IsFalse(Handler(Server()).ReadsKnownHostsInTextMode);

    [TestMethod]
    [DataRow("/home/t", null, "/home/t/.ssh/id_rsa", "/home/t/.ssh/id_rsa", DisplayName = "in HOME/.ssh")]
    [DataRow("/home/t", null, "/home/t/.ssh/id_dsa", "/home/t/.ssh/id_dsa", DisplayName = "id_dsa in HOME/.ssh")]
    [DataRow(null, null, "id_rsa", "id_rsa", DisplayName = "in the working directory")]
    [DataRow("/home/t", "nope", "/home/t/.ssh/id_rsa", "nope", DisplayName = "--key given")]
    [DataRow("/home/t", null, "other", "", DisplayName = "none found")]
    public async Task ExecuteAsync_FirstVerboseLine_NamesThePrivateKeyFileFound(string? home, string? keyOption, string existing, string named)
    {
        (_, string lines) = await RunWithFilesAsync(_ => new() { [existing] = "not a key" }, new SshOptions { PrivateKeyPath = keyOption }, readsInTextMode: false, home);

        StringAssert.StartsWith(lines, $"* SSH: private key file '{named}' | ");
    }

    private static Dictionary<string, string> CrLfKnownHosts(InMemorySshServer server) =>
        new() { ["kh"] = $"{Host} ssh-rsa {Convert.ToBase64String(server.HostKeyBlob)}\r\n" };

    private static async Task<(TransferResult Result, string Lines)> RunWithFilesAsync(
        Func<InMemorySshServer, Dictionary<string, string>> filesFor, SshOptions options, bool readsInTextMode, string? home = null)
    {
        InMemorySshServer server = Server();
        server.Files["/f"] = Hello;
        TranscriptTransferEvents events = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse($"sftp://{Host}/f"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential(User, Password),
            Ssh = options,
            Events = events,
        };
        SshProtocolHandler handler = new(
            server,
            new InMemoryKeyFileSystem(filesFor(server)),
            SshAlgorithmPreferences.OpenSslReference,
            Encoding.UTF8,
            new SystemSshRandomSource(),
            new SystemSshEphemeralKeySource(),
            name => name == "HOME" ? home : null,
            new UnreachableSshAgent())
        {
            ReadsKnownHostsInTextMode = readsInTextMode,
        };

        TransferResult result = await handler.ExecuteAsync(context);
        await server.WhenSessionsEndAsync();
        return (result, string.Join(" | ", events.Transcript));
    }
}
