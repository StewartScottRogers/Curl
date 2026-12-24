using System.Net.Security;

namespace Curl.Networking;

/// <summary>
/// The policy the <c>system_default</c> section of <c>openssl.cnf</c> sets (BL-7301, ADR-1879), each case measured with
/// curl 8.24.0 on OpenSSL 3.5.10.
/// </summary>
[TestClass]
public sealed class OpenSslSystemPolicyTests
{
    private const string BeforeSystemDefault = "openssl_conf = init\n[init]\nssl_conf = ssl\n[ssl]\nsystem_default = tls\n[tls]\n";

    private string _directory = string.Empty;

    [TestInitialize]
    public void CreateDirectory() => _directory = Directory.CreateTempSubdirectory("curl-openssl-policy-").FullName;

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    [DataRow("CipherString = DEFAULT:@SECLEVEL=3", 3)]
    [DataRow("cipherstring = DEFAULT:@SECLEVEL=3", 3)]
    [DataRow("CipherString = @SECLEVEL=3", 3)]
    [DataRow("CipherString = NOSUCH:@SECLEVEL=3", 3)]
    [DataRow("CipherString = DEFAULT:@SECLEVEL=0", 0)]
    [DataRow("Nonsense = 1\nCipherString = DEFAULT:@SECLEVEL=3\nMoreNonsense = 1", 3)]
    [DataRow("a.CipherString = DEFAULT:@SECLEVEL=2\nb.CipherString = DEFAULT:@SECLEVEL=3", 3)]
    [DataRow("a.CipherString = DEFAULT:@SECLEVEL=3\nb.CipherString = DEFAULT", 3)]
    [DataRow("TLS.CipherString = DEFAULT:@SECLEVEL=3\nDTLS.CipherString = DEFAULT:@SECLEVEL=2", null)]
    [DataRow("CipherString = DEFAULT:@SECLEVEL=3\nCipherString = DEFAULT", null)]
    [DataRow("CipherString = DEFAULT:@SECLEVEL=9", null)]
    [DataRow("cipher = DEFAULT:@SECLEVEL=3", null)]
    [DataRow("-cipher = DEFAULT:@SECLEVEL=3", null)]
    public void SecurityLevel_IsTheLastACipherStringSets(string commands, int? expected) =>
        Assert.AreEqual(expected, PolicyOf(commands).SecurityLevel);

    [TestMethod]
    [DataRow("CipherString = ECDHE-RSA-AES256-GCM-SHA384", "TLS_ECDHE_RSA_WITH_AES_256_GCM_SHA384")]
    [DataRow("CipherString = NOSUCH", "")]
    [DataRow("CipherString =", "")]
    [DataRow("CipherString = @SECLEVEL=3", "")]
    [DataRow("CipherString = ECDHE-RSA-AES256-GCM-SHA384:@NOPE", null)]
    [DataRow("CipherString = DEFAULT:@SECLEVEL=3", null)]
    [DataRow("MinProtocol = TLSv1.3", null)]
    public void Tls12Suites_AreWhatACipherStringSelects(string commands, string? expected) =>
        Assert.AreEqual(expected, Joined(PolicyOf(commands).Tls12Suites));

    [TestMethod]
    [DataRow("Ciphersuites = TLS_CHACHA20_POLY1305_SHA256", "TLS_CHACHA20_POLY1305_SHA256")]
    [DataRow("Ciphersuites = NOSUCH:TLS_CHACHA20_POLY1305_SHA256", "TLS_CHACHA20_POLY1305_SHA256")]
    [DataRow("Ciphersuites =", "")]
    [DataRow("Ciphersuites = NOSUCH", null)]
    [DataRow("Ciphersuites = TLS_AES_256_GCM_SHA384:TLS_CHACHA20_POLY1305_SHA256:TLS_AES_128_GCM_SHA256", null)]
    public void Tls13Suites_AreTheKnownOnesNamed(string commands, string? expected) =>
        Assert.AreEqual(expected, Joined(PolicyOf(commands).Tls13Suites));

    [TestMethod]
    [DataRow("Groups = secp384r1", "secp384r1", null)]
    [DataRow("Curves = secp384r1", "secp384r1", null)]
    [DataRow("Groups = secp384r1\nCurves = nosuch", "secp384r1", null)]
    [DataRow("Groups = nosuch", null, null)]
    [DataRow("SignatureAlgorithms = RSA-PSS+SHA512", null, "RSA-PSS+SHA512")]
    [DataRow("SignatureAlgorithms = nosuch", null, null)]
    [DataRow("ClientSignatureAlgorithms = RSA-PSS+SHA512", null, null)]
    public void GroupsAndSignatureAlgorithms_AreTheUsableValues(string commands, string? groups, string? signatureAlgorithms)
    {
        var policy = PolicyOf(commands);

        Assert.AreEqual(groups, policy.Groups);
        Assert.AreEqual(signatureAlgorithms, policy.SignatureAlgorithms);
    }

    [TestMethod]
    [DataRow("openssl_conf = d\n[d]\nssl_conf = s\nproviders = nosuch\n[s]\nsystem_default = t\n", true, DisplayName = "a module after ssl_conf fails")]
    [DataRow("openssl_conf = d\n[d]\nproviders = p\nssl_conf.1 = s\n[p]\n[s]\nsystem_default = t\n", true, DisplayName = "a module before it is set up")]
    [DataRow("[default]\nopenssl_conf = d\n[ d ]\nssl_conf = s\n[ s ]\nsystem_default = t\n", true, DisplayName = "the default section named")]
    [DataRow("openssl_conf = d\n[d]\nproviders = nosuch\nssl_conf = s\n[s]\nsystem_default = t\n", false, DisplayName = "a module before ssl_conf fails")]
    [DataRow("openssl_conf = d\n[d]\nnosuchmodule = t\nssl_conf = s\n[s]\nsystem_default = t\n", false, DisplayName = "an unknown module before ssl_conf")]
    [DataRow("openssl_conf = d\n[d]\nssl_conf = s\n[s]\nother = nosuch\nsystem_default = t\n", false, DisplayName = "another configuration names no section")]
    [DataRow("openssl_conf = d\n[d]\nssl_conf = s\n[s]\nserver = t\n", false, DisplayName = "no system_default")]
    [DataRow("openssl_conf = d\n[d]\nssl_conf = nosuch\n", false, DisplayName = "no such ssl section")]
    [DataRow("openssl_conf = d\n[d]\nproviders = t\n", false, DisplayName = "no ssl_conf")]
    [DataRow("openssl_conf = nosuch\n", false, DisplayName = "no such init section")]
    [DataRow("curl = d\n[d]\nssl_conf = s\n[s]\nsystem_default = t\n", false, DisplayName = "another program's name")]
    [DataRow("not an assignment\n", false, DisplayName = "a line that does not parse")]
    public void Read_HoldsTheSectionOnlyWhenOpenSslReachesIt(string before, bool isReached) =>
        Assert.AreEqual(isReached ? 3 : null, PolicyIn(before + "[t]\nCipherString = DEFAULT:@SECLEVEL=3").SecurityLevel);

    [TestMethod]
    public void Read_WithoutTheVariable_TakesTheFirstUsualFileThereIs()
    {
        string file = Save(BeforeSystemDefault + "CipherString = DEFAULT:@SECLEVEL=3");
        string missing = Path.Combine(_directory, "missing.cnf");

        Assert.AreEqual(3, OpenSslSystemPolicy.Read(_ => null, [missing, file]).SecurityLevel);
        Assert.AreSame(OpenSslSystemPolicy.None, OpenSslSystemPolicy.Read(_ => null, [missing]));
        Assert.AreSame(OpenSslSystemPolicy.None, OpenSslSystemPolicy.Read(name => name == "OPENSSL_CONF" ? missing : null, [file]));
    }

    // Ubuntu's own file sets level 2, which is OpenSSL's: such a system tells its sessions apart from no other.
    [TestMethod]
    public void Text_TellsPoliciesApartAndIsNullForNone()
    {
        string[] commands =
        [
            "CipherString = DEFAULT:@SECLEVEL=3",
            "CipherString = AES256-GCM-SHA384",
            "Ciphersuites = TLS_AES_128_GCM_SHA256",
            "Groups = secp384r1",
            "SignatureAlgorithms = RSA-PSS+SHA512",
        ];

        Assert.IsNull(PolicyOf("CipherString = DEFAULT:@SECLEVEL=2").Text);
        Assert.HasCount(commands.Length, commands.Select(command => PolicyOf(command).Text).Where(text => text is not null).Distinct().ToArray());
    }

    [TestMethod]
    public void AppliedTo_TheSchannelBuild_ChangesNothing()
    {
        var options = new TlsClientOptions();

        Assert.AreSame(options, OpenSslSystemPolicy.AppliedTo(options, matchesSchannelBuild: true));
        Assert.IsNull(OpenSslSystemPolicy.AppliedTo(null!, matchesSchannelBuild: false));
        Assert.AreSame(
            OpenSslSystemPolicy.AppliedTo(options, matchesSchannelBuild: false).SystemPolicy,
            OpenSslSystemPolicy.AppliedTo(options, matchesSchannelBuild: false).SystemPolicy,
            "read once");
    }

    internal static OpenSslSystemPolicy PolicyIn(string directory, string commands)
    {
        string path = Path.Combine(directory, "openssl.cnf");
        File.WriteAllText(path, BeforeSystemDefault + commands);
        return OpenSslSystemPolicy.Read(name => name == "OPENSSL_CONF" ? path : null, []);
    }

    private static string? Joined(IReadOnlyList<TlsCipherSuite>? suites) => suites is null ? null : string.Join(':', suites);

    private OpenSslSystemPolicy PolicyOf(string commands) => PolicyIn(_directory, commands);

    private OpenSslSystemPolicy PolicyIn(string text)
    {
        string path = Save(text);
        return OpenSslSystemPolicy.Read(name => name == "OPENSSL_CONF" ? path : null, []);
    }

    private string Save(string text)
    {
        string path = Path.Combine(_directory, "openssl.cnf");
        File.WriteAllText(path, text);
        return path;
    }
}
