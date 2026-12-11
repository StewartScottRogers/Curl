using Curl.Conformance.SshServer;
using Curl.Core.FileSystem;
using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;
using Curl.Ssh;
using Curl.Ssh.KeyExchange;

namespace Curl.Extension.SshJump;

/// <summary>
/// Pins how <c>--knownhosts</c>, <c>--hostpubsha256</c> and <c>-k</c> apply to the jump host (ADR-1619). No test
/// reads the real home directory: the environment answers nothing, so the default known-hosts file is missing.
/// </summary>
[TestClass]
public sealed class SshJumpHostKeyTrustTests
{
    private static readonly SshJumpHost JumpHost = new(SshServerClientAccount.User, SshServerClientAccount.Password, "jump.example", 22);

    private static readonly ConnectTarget HttpTarget = new("target.example", 80, UseTls: false);

    [TestMethod]
    public async Task ConnectAsync_KnownHostsFileTrustingTheJumpHost_ConnectsWithNoDefaultKnownHosts()
    {
        using TrustFiles files = new();

        ConnectResult result = await ConnectAsync(new SshJumpHostKeyTrust(KnownHostsFile: files.Trusting("jump.example")), HttpTarget);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task ConnectAsync_KnownHostsFileNotTrustingTheJumpHost_FailsWithExit60()
    {
        using TrustFiles files = new();

        ConnectResult result = await ConnectAsync(new SshJumpHostKeyTrust(KnownHostsFile: files.Trusting("another.example")), HttpTarget);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
    }

    [TestMethod]
    public async Task ConnectAsync_NoKnownHostsFileGiven_FailsWithExit60WhenTheDefaultFileIsMissing()
    {
        ConnectResult result = await ConnectAsync(new SshJumpHostKeyTrust(), HttpTarget);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
    }

    [TestMethod]
    public async Task ConnectAsync_PinOfTheJumpHostsKeyWithAnHttpTarget_ConnectsWithNoKnownHosts()
    {
        ConnectResult result = await ConnectAsync(new SshJumpHostKeyTrust(HostPublicKeySha256: SshServerHostKey.Sha256Fingerprint), HttpTarget);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task ConnectAsync_WrongPinWithAnHttpTarget_FailsWithExit60()
    {
        ConnectResult result = await ConnectAsync(new SshJumpHostKeyTrust(HostPublicKeySha256: "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA"), HttpTarget);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
    }

    [TestMethod]
    [DataRow("sftp")]
    [DataRow("SCP")]
    public async Task ConnectAsync_PinWithAnSshTarget_StaysTheTargetsAndTheJumpHostIsCheckedAgainstKnownHosts(string scheme)
    {
        using TrustFiles files = new();
        ConnectTarget sshTarget = new("target.example", 22, UseTls: false) { PoolScheme = scheme };
        SshJumpHostKeyTrust wrongPin = new(files.Trusting("jump.example"), "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA");

        ConnectResult trusted = await ConnectAsync(wrongPin, sshTarget);
        ConnectResult unknown = await ConnectAsync(new SshJumpHostKeyTrust(HostPublicKeySha256: SshServerHostKey.Sha256Fingerprint), sshTarget);

        Assert.AreEqual(CurlExitCode.Ok, trusted.ExitCode);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, unknown.ExitCode);
    }

    [TestMethod]
    public async Task ConnectAsync_Insecure_SkipsTheJumpHostKeyCheck()
    {
        using TrustFiles files = new();

        ConnectResult noFile = await ConnectAsync(new SshJumpHostKeyTrust(Insecure: true), HttpTarget);
        ConnectResult otherFile = await ConnectAsync(new SshJumpHostKeyTrust(files.Trusting("another.example"), Insecure: true), HttpTarget);

        Assert.AreEqual(CurlExitCode.Ok, noFile.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, otherFile.ExitCode);
    }

    [TestMethod]
    public void Of_ReadsTheKnownHostsFileThePinAndInsecureFromTheOptionGroup()
    {
        ExtensionOptionValues values = new(new Dictionary<string, string>(), new ExtensionTlsTrust(Insecure: true), sshTrust: new ExtensionSshTrust("kh", "pin"));

        Assert.AreEqual(new SshJumpHostKeyTrust("kh", "pin", Insecure: true), SshJumpHostKeyTrust.Of(values));
        Assert.AreEqual(new SshJumpHostKeyTrust(), SshJumpHostKeyTrust.Of(ExtensionOptionValues.None));
    }

    [TestMethod]
    public void OptionsFor_GivenFileOverridesTheDefault_AndInsecureHasNoFile()
    {
        Assert.AreEqual("given", new SshJumpHostKeyTrust("given").OptionsFor(HttpTarget, "default").KnownHostsPath);
        Assert.AreEqual("default", new SshJumpHostKeyTrust().OptionsFor(HttpTarget, "default").KnownHostsPath);
        Assert.IsNull(new SshJumpHostKeyTrust("given", Insecure: true).OptionsFor(HttpTarget, "default").KnownHostsPath);
    }

    private static async Task<ConnectResult> ConnectAsync(SshJumpHostKeyTrust trust, ConnectTarget target)
    {
        InMemoryJumpHost jump = new((transport, _) => transport.WritePacketAsync(InMemoryJumpHost.Confirmation(), CancellationToken.None).AsTask());
        SshJumpServices services = new(new PhysicalFileSystem(), _ => null, new SystemSshRandomSource(), new SystemSshEphemeralKeySource(), null);
        ConnectResult result = await new SshJumpConnector(JumpHost, jump, services, hostKeyTrust: trust).ConnectAsync(target, CancellationToken.None);
        if (result.Connection is { } connection)
        {
            await connection.DisposeAsync();
            await jump.Session!;
        }

        return result;
    }

    private sealed class TrustFiles : IDisposable
    {
        private readonly string directory = Directory.CreateTempSubdirectory("ssh-jump-trust-").FullName;

        internal string Trusting(string host)
        {
            string path = Path.Combine(directory, $"{host}-known_hosts");
            File.WriteAllText(path, $"{host} ssh-ed25519 {Convert.ToBase64String(SshServerHostKey.Blob)}\n");
            return path;
        }

        public void Dispose() => Directory.Delete(directory, recursive: true);
    }
}
