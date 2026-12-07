using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.HttpCache;

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>
/// Fitness finding EXT-163 (BL-6520, ADR-1541): a TLS client certificate is a credential, so a response fetched with
/// one is not served to a request with no certificate, another certificate or the same file changed, and a repeat with
/// the same certificate still hits.
/// </summary>
[TestClass]
public sealed class FitnessExt163Tests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(), "httpcache-ext163-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    public async Task ExecuteAsync_AResponseFetchedWithAClientCertificate_IsNotServedToNoCertificateOrAnotherOne()
    {
        var alice = Pem("alice.pem", "alice-cert");
        var bob = Pem("bob.pem", "bob-cert");
        await GetAsync(Options(new ExtensionClientCertificates(Certificate: alice, CertificateType: "PEM")));

        Assert.IsTrue(await ReachesOriginAsync(Options(new ExtensionClientCertificates())), "no certificate");
        Assert.IsTrue(await ReachesOriginAsync(Options(new ExtensionClientCertificates(Certificate: bob, CertificateType: "PEM"))), "another certificate");
        Assert.IsFalse(await ReachesOriginAsync(Options(new ExtensionClientCertificates(Certificate: alice, CertificateType: "PEM"))), "the same certificate hits");
    }

    [TestMethod]
    public async Task ExecuteAsync_AClientCertificateFileChangedAtTheSamePath_Misses()
    {
        var certificate = Pem("c.pem", "first");
        var certificates = new ExtensionClientCertificates(Certificate: certificate);
        await GetAsync(Options(certificates));

        File.WriteAllText(certificate, "second");

        Assert.IsTrue(await ReachesOriginAsync(Options(certificates)));
    }

    [TestMethod]
    public async Task ExecuteAsync_AnotherKeyFileTypeOrProxyCertificate_Misses()
    {
        var certificate = Pem("c.pem", "cert");
        var keyOne = Pem("one.key", "k1");
        var keyTwo = Pem("two.key", "k2");
        await GetAsync(Options(new ExtensionClientCertificates(Certificate: certificate, CertificateType: "PEM", Key: keyOne, ProxyCertificate: certificate)));

        Assert.IsTrue(await ReachesOriginAsync(Options(new ExtensionClientCertificates(Certificate: certificate, CertificateType: "PEM", Key: keyTwo, ProxyCertificate: certificate))), "another key");
        Assert.IsTrue(await ReachesOriginAsync(Options(new ExtensionClientCertificates(Certificate: certificate, CertificateType: "DER", Key: keyOne, ProxyCertificate: certificate))), "another type");
        Assert.IsTrue(await ReachesOriginAsync(Options(new ExtensionClientCertificates(Certificate: certificate, CertificateType: "PEM", Key: keyOne))), "no proxy certificate");
        Assert.IsTrue(await ReachesOriginAsync(Options(new ExtensionClientCertificates(ProxyCertificate: certificate))), "proxy certificate alone");
        Assert.IsFalse(await ReachesOriginAsync(Options(new ExtensionClientCertificates(Certificate: certificate, CertificateType: "pem", Key: keyOne, ProxyCertificate: certificate))), "type case does not matter");
    }

    [TestMethod]
    public async Task ExecuteAsync_ACertificateThatIsNotAFile_IsKeyedOnItsNameAlone()
    {
        var pkcs11 = new ExtensionClientCertificates(Certificate: "pkcs11:token=a");
        await GetAsync(Options(pkcs11));

        Assert.IsFalse(await ReachesOriginAsync(Options(pkcs11)), "the same name hits");
        Assert.IsTrue(await ReachesOriginAsync(Options(new ExtensionClientCertificates(Certificate: "pkcs11:token=b"))), "another name");
    }

    [TestMethod]
    public async Task ExecuteAsync_ACertificateAndACredentialOption_AreBothPartOfTheKey()
    {
        var certificate = new ExtensionClientCertificates(Certificate: Pem("c.pem", "cert"));
        await GetAsync(Options(certificate, ("user-from-keychain", "ck")));

        Assert.IsTrue(await ReachesOriginAsync(Options(certificate)), "certificate only");
        Assert.IsTrue(await ReachesOriginAsync(Options(new ExtensionClientCertificates(), ("user-from-keychain", "ck"))), "option only");
        Assert.IsFalse(await ReachesOriginAsync(Options(certificate, ("user-from-keychain", "ck"))), "both hit");
    }

    [TestMethod]
    public void MaterialOf_NamesNoSecretAndIsNullForNone()
    {
        Assert.IsNull(ClientCertificateIdentity.MaterialOf(new ExtensionClientCertificates()));

        var material = ClientCertificateIdentity.MaterialOf(new ExtensionClientCertificates(Certificate: Pem("c.pem", "SECRET-BYTES"), Key: Pem("k.key", "KEY-BYTES")))!;

        Assert.StartsWith("clientcert=", material);
        Assert.DoesNotContain("SECRET-BYTES", material);
        Assert.DoesNotContain("KEY-BYTES", material);
        Assert.IsNotNull(ClientCertificateIdentity.MaterialOf(new ExtensionClientCertificates(Key: Pem("only.key", "k"))), "a key alone");
    }

    private string Pem(string name, string content)
    {
        var path = Path.Combine(_directory, name);
        File.WriteAllText(path, content);
        return path;
    }

    private ExtensionOptionValues Options(ExtensionClientCertificates certificates, params (string Name, string Value)[] given) =>
        new(
            new Dictionary<string, string>([.. given.Select(pair => KeyValuePair.Create(pair.Name, pair.Value)), KeyValuePair.Create(HttpCacheExtension.Option.Name, Path.Combine(_directory, "cache"))]),
            clientCertificates: certificates);

    private static async Task GetAsync(ExtensionOptionValues values) =>
        await HttpCacheExtension.HookFor(values)!.ExecuteAsync(Context(), async given =>
        {
            await given.HeaderOutput!.WriteAsync(Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nCache-Control: max-age=600\r\n\r\n"));
            await given.Output.WriteAsync("stored"u8.ToArray());
            return TransferResult.Success(6) with
            {
                Report = new TransferReport { ResponseCode = 200, ResponseHeaders = [new("Cache-Control", "max-age=600")] },
            };
        });

    /// <summary>True when the request was not answered from the cache.</summary>
    private static async Task<bool> ReachesOriginAsync(ExtensionOptionValues values)
    {
        var reached = false;
        await HttpCacheExtension.HookFor(values)!.ExecuteAsync(Context(), given =>
        {
            reached = true;
            return ValueTask.FromResult(TransferResult.Success(0));
        });
        return reached;
    }

    private static TransferContext Context() => new()
    {
        Url = CurlUrl.Parse("https://127.0.0.1:26001/s1"),
        Output = new MemoryStream(),
        HeaderOutput = new MemoryStream(),
        DumpHeaderOutput = new MemoryStream(),
        Http = new HttpRequestOptions(),
        TimeProvider = new FixedTimeProvider(Noon.AddSeconds(1)),
    };
}
