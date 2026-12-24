using System.Text;

using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>The settings a TLS session is resumed under only when they are unchanged (STD-591, ADR-1801).</summary>
[TestClass]
public sealed class TlsSessionVerificationKeyTests
{
    private string _directory = string.Empty;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    public static IEnumerable<object[]> OneSettingEach =>
    [
        [new TlsClientOptions(Insecure: true)],
        [new TlsClientOptions(Insecure: true, ChecksHostNameWhenInsecure: true)],
        [new TlsClientOptions(RequireCertificateStatus: true)],
        [new TlsClientOptions(SkipRevocationCheck: true)],
        [new TlsClientOptions(RevocationCheckBestEffort: true)],
        [new TlsClientOptions(Ciphers: "DEFAULT@SECLEVEL=3")],
        [new TlsClientOptions(Tls13Ciphers: "TLS_AES_128_GCM_SHA256")],
        [new TlsClientOptions(Curves: "X25519")],
        [new TlsClientOptions(SignatureAlgorithms: "ed25519")],
        [new TlsClientOptions(CaCertificateBlob: new byte[] { 1 })],
        [new TlsClientOptions(CaCertificateBlob: new byte[] { 2 })],
        [new TlsClientOptions(CaCertificateDirectory: "no-such-directory")],
        [new TlsClientOptions(PinnedPublicKey: "sha256//AAAA")],
        [new TlsClientOptions(PinnedPublicKey: "sha256//BBBB")],
        [new TlsClientOptions(ClientCertificate: "client.pem")],
        [new TlsClientOptions(ClientCertificate: "client.pem", PrivateKey: "client.key")],
        [new TlsClientOptions(ClientCertificateBlob: new byte[] { 1 })],
        [new TlsClientOptions(ClientCertificateBlob: new byte[] { 1 }, PrivateKeyBlob: new byte[] { 2 })],
        [new TlsClientOptions(AutoClientCertificate: true)],
        [new TlsClientOptions(MinimumVersion: TlsVersion.Tls13)],
        [new TlsClientOptions(MaximumVersion: TlsVersion.Tls13)],
        [new TlsClientOptions { UsesNativeCaStore = true }],
    ];

    [TestInitialize]
    public void CreateDirectory() => _directory = Directory.CreateTempSubdirectory("curl-session-key-").FullName;

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    public void Of_DefaultSettings_IsEmpty() => Assert.AreEqual(string.Empty, TlsSessionVerificationKey.Of(new TlsClientOptions()));

    [TestMethod]
    [DynamicData(nameof(OneSettingEach))]
    public void Of_OneSetting_DiffersFromEveryOtherAndRepeats(TlsClientOptions options)
    {
        string key = TlsSessionVerificationKey.Of(options);

        Diagnostics.Act("key", key);
        Assert.AreNotEqual(string.Empty, key);
        Assert.HasCount(1, OneSettingEach.Where(other => TlsSessionVerificationKey.Of((TlsClientOptions)other[0]) == key).ToArray());
    }

    [TestMethod]
    public void Of_APeer_NamesTheServerItsRouteAndAnotherCheckedName()
    {
        TlsSessionPeer peer = new("https", "Example.com", 8443, "Http proxy:3128", "other:9443");
        TlsClientOptions verifying = new();
        TlsClientOptions insecure = new(Insecure: true);

        string key = TlsSessionVerificationKey.Of("example.com", peer, verifying);

        Diagnostics.Act("key", key);
        Assert.StartsWith("https:example.com:8443:VIA", key);
        Assert.AreEqual(key, TlsSessionVerificationKey.Of("EXAMPLE.com", peer with { DialledInstead = null }, verifying), "a verified server may be dialled elsewhere");
        Assert.AreNotEqual(key, TlsSessionVerificationKey.Of("dc1.example.com", peer, verifying), "another name checked");
        Assert.AreNotEqual(key, TlsSessionVerificationKey.Of("example.com", peer with { Route = null }, verifying), "no proxy");
        Assert.AreNotEqual(TlsSessionVerificationKey.Of("example.com", peer, insecure), TlsSessionVerificationKey.Of("example.com", peer with { DialledInstead = null }, insecure), "under -k");
    }

    [TestMethod]
    [DataRow("ca")]
    [DataRow("crl")]
    [DataRow("pin")]
    [DataRow("cert")]
    public void Of_FileOption_ChangesWithTheFilesContents(string option)
    {
        TlsClientOptions options = Naming(option, Write("file.pem", "one"));
        string key = TlsSessionVerificationKey.Of(options);
        Assert.AreEqual(key, TlsSessionVerificationKey.Of(options), "unchanged contents");

        Write("file.pem", "two");

        Assert.AreNotEqual(key, TlsSessionVerificationKey.Of(options));
    }

    [TestMethod]
    [DataRow("ca")]
    [DataRow("crl")]
    [DataRow("pin")]
    [DataRow("cert")]
    public void Of_FileWhoseContentsCannotBeRead_IsNeverTheSameTwice(string option)
    {
        TlsClientOptions options = Naming(option, Write("empty.pem", string.Empty));

        Assert.AreNotEqual(TlsSessionVerificationKey.Of(options), TlsSessionVerificationKey.Of(options));
    }

    [TestMethod]
    public void Of_PinThatIsAnEmptyOrMissingFile_IsNeverTheSameTwice()
    {
        TlsClientOptions empty = new(PinnedPublicKey: string.Empty);
        TlsClientOptions missing = new(PinnedPublicKey: Path.Combine(_directory, "missing.pem"));

        Assert.AreNotEqual(TlsSessionVerificationKey.Of(empty), TlsSessionVerificationKey.Of(empty));
        Assert.AreNotEqual(TlsSessionVerificationKey.Of(missing), TlsSessionVerificationKey.Of(missing));
    }

    [TestMethod]
    public void Of_EmptyFileNames_AddNothing() => Assert.AreEqual(
        string.Empty,
        TlsSessionVerificationKey.Of(new TlsClientOptions(CaCertificateFile: string.Empty, CertificateRevocationListFile: string.Empty, ClientCertificate: string.Empty, PrivateKey: string.Empty)));

    [TestMethod]
    public void Of_CaDirectory_ChangesOnlyWithTheHashedFilesOpenSslReads()
    {
        TlsClientOptions options = new(CaCertificateDirectory: _directory);
        string none = TlsSessionVerificationKey.Of(options);

        Write("readme.txt", "text");
        Write("12345678", "text");
        Assert.AreEqual(none, TlsSessionVerificationKey.Of(options), "no hashed file");

        Write("12345678.0", "one");
        string certificate = TlsSessionVerificationKey.Of(options);
        Assert.AreNotEqual(none, certificate);
        Assert.AreEqual(certificate, TlsSessionVerificationKey.Of(options), "unchanged contents");

        Write("12345678.0", "two");
        string changed = TlsSessionVerificationKey.Of(options);
        Assert.AreNotEqual(certificate, changed);

        Write("12345678.r0", "list");
        string revocationList = TlsSessionVerificationKey.Of(options);
        Assert.AreNotEqual(changed, revocationList, "an added revocation list");

        Write("12345678.r0", string.Empty);
        string unreadable = TlsSessionVerificationKey.Of(options);
        Assert.AreNotEqual(revocationList, unreadable, "a list that cannot be read");
        Assert.AreEqual(unreadable, TlsSessionVerificationKey.Of(options), "which adds nothing");
    }

    // A session received before the administrator raised the level is not offered after it (BL-7301, ADR-1879).
    [TestMethod]
    public void Of_ASystemPolicy_DiffersFromNoneAndFromAnother()
    {
        string none = TlsSessionVerificationKey.Of(new TlsClientOptions());
        string three = TlsSessionVerificationKey.Of(new TlsClientOptions { SystemPolicy = OpenSslSystemPolicyTests.PolicyIn(_directory, "CipherString = DEFAULT:@SECLEVEL=3") });
        string four = TlsSessionVerificationKey.Of(new TlsClientOptions { SystemPolicy = OpenSslSystemPolicyTests.PolicyIn(_directory, "CipherString = DEFAULT:@SECLEVEL=4") });

        Assert.AreNotEqual(none, three);
        Assert.AreNotEqual(three, four);
    }

    [TestMethod]
    public void Of_AnOptionsText_CannotReadAsAnotherOptionsPart()
    {
        string curves = TlsSessionVerificationKey.Of(new TlsClientOptions(Curves: "X25519"));

        Assert.AreNotEqual(
            TlsSessionVerificationKey.Of(new TlsClientOptions(Ciphers: "DEFAULT", Curves: "X25519")),
            TlsSessionVerificationKey.Of(new TlsClientOptions(Ciphers: "DEFAULT" + curves)));
    }

    private string Write(string name, string contents)
    {
        string path = Path.Combine(_directory, name);
        File.WriteAllText(path, contents, Encoding.ASCII);
        return path;
    }

    private static TlsClientOptions Naming(string option, string path) => option switch
    {
        "ca" => new TlsClientOptions(CaCertificateFile: path),
        "crl" => new TlsClientOptions(CertificateRevocationListFile: path),
        "pin" => new TlsClientOptions(PinnedPublicKey: path),
        _ => new TlsClientOptions(ClientCertificate: path),
    };
}
