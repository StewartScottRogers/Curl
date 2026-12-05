namespace Curl.Conformance;

/// <summary>
/// Pins <see cref="UpstreamTest3500Script"/>: upstream's <c>tests/libtest/test3500.pl</c> writing the hashed
/// <c>known_hosts</c> file, its usage, its two file errors and the key it cannot parse. The expected lines are what
/// curl 8.23.0's Perl wrote for the same key file and target (measured on 2026-12-03).
/// </summary>
[TestClass]
public sealed class UpstreamTest3500ScriptTests
{
    private const string Script = "/srcdir/libtest/test3500.pl";

    private const string Ed25519KeyLine = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIAqmXRY8k+W9GtpWxYru6ELAXYHdXqjf33ziITGTiJUN";

    private const string SaltBase64 = "Y3VybC1rbm93bmhvc3RzLXRlc3Q=";

    private string folder = null!;

    [TestInitialize]
    public void CreateFolder() =>
        folder = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "log", $"test3500-{Guid.NewGuid():N}")).FullName.Replace('\\', '/');

    [TestCleanup]
    public void DeleteFolder() => Directory.Delete(folder, recursive: true);

    private string HostKeyFile(string text)
    {
        string path = $"{folder}/host.pub";
        File.WriteAllText(path, text);
        return path;
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("/srcdir/libtest/test1022.pl a b c")]
    public void Run_AnotherProgram_ReturnsNull(string arguments)
    {
        Assert.IsNull(UpstreamTest3500Script.Run(arguments));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow(" a b")]
    [DataRow(" a b c d")]
    public void Run_NotThreeArguments_PrintsTheUsageAndExitsOne(string words)
    {
        Assert.AreEqual(new UpstreamPerlOneLinerResult(1, $"Usage: {Script} host-public-key known-hosts-file target\n"), UpstreamTest3500Script.Run(Script + words));
    }

    [TestMethod]
    public void Run_MissingKeyFile_PrintsNoSuchFileAndExitsOne()
    {
        Assert.AreEqual(new UpstreamPerlOneLinerResult(1, "No such file or directory\n"), UpstreamTest3500Script.Run($"{Script} {folder}/none {folder}/known t"));
        Assert.IsFalse(File.Exists($"{folder}/known"));
    }

    [TestMethod]
    public void Run_KnownHostsFileInAFolderThatIsNotThere_PrintsNoSuchFileAndExitsOne()
    {
        string key = HostKeyFile(Ed25519KeyLine + "\n");

        Assert.AreEqual(new UpstreamPerlOneLinerResult(1, "No such file or directory\n"), UpstreamTest3500Script.Run($"{Script} {key} {folder}/missing/known t"));
    }

    [TestMethod]
    [DataRow("\n")]
    [DataRow("")]
    [DataRow("ssh-rsa\n")]
    [DataRow("   ssh-rsa AAAA\n")]
    [DataRow("0 AAAA\n")]
    [DataRow("ssh-rsa 0\n")]
    public void Run_KeyLineWithoutAnAlgorithmAndAKey_PrintsTheParseFailureAndExitsOne(string keyLine)
    {
        string key = HostKeyFile(keyLine);

        Assert.AreEqual(new UpstreamPerlOneLinerResult(1, "Failed parsing SSH host public key\n"), UpstreamTest3500Script.Run($"{Script} {key} {folder}/known t"));
        Assert.IsFalse(File.Exists($"{folder}/known"));
    }

    [TestMethod]
    public void Run_Ed25519HostKey_WritesTheUnrelatedEntryWithTheRsaKeyThenTheTargetsOwn()
    {
        string key = HostKeyFile(Ed25519KeyLine + " comment\n");

        UpstreamPerlOneLinerResult? result = UpstreamTest3500Script.Run($"{Script} {key} {folder}/known \"[127.0.0.1]:9003\"");

        Assert.AreEqual(new UpstreamPerlOneLinerResult(0, ""), result);
        string[] lines = File.ReadAllLines($"{folder}/known");
        Assert.HasCount(2, lines);
        Assert.StartsWith($"|1|{SaltBase64}|62Tg3Yd52P77eSgWsoY9Gi/3jI8= ssh-rsa AAAAB3NzaC1yc2EAAAADAQABAAABAQCgSyqrUP2xhqLqkyopVapoKeucYIpZXeUqj", lines[0]);
        Assert.AreEqual($"|1|{SaltBase64}|5Q/Z4pKo05Aq3RS1BpywPY+WjVM= {Ed25519KeyLine}", lines[1]);
    }

    [TestMethod]
    public void Run_RsaHostKey_WritesTheUnrelatedEntryWithTheEd25519KeyThenTheTargetsOwn()
    {
        string key = HostKeyFile("ssh-rsa AAAAB3NzaC1yc2EAAAADAQABAAAB\n");

        UpstreamPerlOneLinerResult? result = UpstreamTest3500Script.Run($"{Script} {key} {folder}/known \"[127.0.0.1]:9003\"");

        Assert.AreEqual(new UpstreamPerlOneLinerResult(0, ""), result);
        string[] lines = File.ReadAllLines($"{folder}/known");
        Assert.AreEqual($"|1|{SaltBase64}|62Tg3Yd52P77eSgWsoY9Gi/3jI8= {Ed25519KeyLine}", lines[0]);
        Assert.AreEqual($"|1|{SaltBase64}|5Q/Z4pKo05Aq3RS1BpywPY+WjVM= ssh-rsa AAAAB3NzaC1yc2EAAAADAQABAAAB", lines[1]);
    }

    [TestMethod]
    public void Run_NullArguments_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => UpstreamTest3500Script.Run(null!));
    }
}
