using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.HttpCache;

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>
/// Fitness finding EXT-178 (BL-6583, ADR-1565): a response fetched with certificate checking off (<c>-k</c>) is not served
/// to a later request that verifies, so that request reaches the server and fails as it does without the cache; a repeat
/// of the <c>-k</c> request still hits, and every other trust setting keys its own entry.
/// </summary>
[TestClass]
public sealed class FitnessExt178Tests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(), "httpcache-ext178-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    public async Task ExecuteAsync_AResponseFetchedWithInsecure_IsNotServedToAVerifiedRequestWhichFailsAsTheOriginDoes()
    {
        await GetAsync(Options(new ExtensionTlsTrust(Insecure: true)));

        var output = new MemoryStream();
        var result = await HttpCacheExtension.HookFor(Options(new ExtensionTlsTrust()))!.ExecuteAsync(Context(output), _ =>
            ValueTask.FromResult(TransferResult.Failure(CurlExitCode.PeerFailedVerification, "schannel: SEC_E_UNTRUSTED_ROOT")));

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.AreEqual(0, output.Length, "step 1's body is not written");
        Assert.IsFalse(await ReachesOriginAsync(Options(new ExtensionTlsTrust(Insecure: true))), "a repeat of the -k request still hits");
    }

    [TestMethod]
    public async Task ExecuteAsync_AResponseFetchedVerified_IsNotServedToAnInsecureRequest()
    {
        await GetAsync(Options(new ExtensionTlsTrust()));

        Assert.IsTrue(await ReachesOriginAsync(Options(new ExtensionTlsTrust(Insecure: true))), "-k");
        Assert.IsFalse(await ReachesOriginAsync(Options(new ExtensionTlsTrust())), "a verified repeat hits");
    }

    [TestMethod]
    public async Task ExecuteAsync_EachOtherTrustSetting_KeysItsOwnEntry()
    {
        await GetAsync(Options(new ExtensionTlsTrust()));
        ExtensionTlsTrust[] others =
        [
            new(CaCertificateFile: "ca.pem"),
            new(CaCertificateDirectory: "cadir"),
            new(SkipRevocationCheck: true),
            new(PinnedPublicKey: "sha256//AAAA"),
            new(ProxyInsecure: true),
            new(ProxyCaCertificateFile: "pca.pem"),
            new(ProxyCaCertificateDirectory: "pcadir"),
            new(ProxyPinnedPublicKey: "sha256//BBBB"),
        ];

        foreach (var trust in others)
        {
            Assert.IsTrue(await ReachesOriginAsync(Options(trust)), trust.ToString());
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_ATrustSettingAndAClientCertificate_AreBothPartOfTheKey()
    {
        var certificate = new ExtensionClientCertificates(Certificate: "pkcs11:token=a");
        var insecure = new ExtensionTlsTrust(Insecure: true);
        await GetAsync(Options(insecure, certificate));

        Assert.IsTrue(await ReachesOriginAsync(Options(insecure)), "trust setting only");
        Assert.IsTrue(await ReachesOriginAsync(Options(new ExtensionTlsTrust(), certificate)), "certificate only");
        Assert.IsFalse(await ReachesOriginAsync(Options(insecure, certificate)), "both hit");
    }

    [TestMethod]
    public void MaterialOf_IsNullForTheDefaultAndLabelsEachSetting()
    {
        Assert.IsNull(TlsTrustIdentity.MaterialOf(new ExtensionTlsTrust()));

        var material = TlsTrustIdentity.MaterialOf(new ExtensionTlsTrust(Insecure: true, CaCertificateFile: "ca.pem", ProxyPinnedPublicKey: "sha256//B"));

        Assert.AreEqual("tls.insecure\ntls.cacert=ca.pem\ntls.proxy-pinnedpubkey=sha256//B", material);
    }

    private ExtensionOptionValues Options(ExtensionTlsTrust trust, ExtensionClientCertificates? certificates = null) =>
        new(
            new Dictionary<string, string> { [HttpCacheExtension.Option.Name] = Path.Combine(_directory, "cache") },
            tlsTrust: trust,
            clientCertificates: certificates);

    private static async Task GetAsync(ExtensionOptionValues values) =>
        await HttpCacheExtension.HookFor(values)!.ExecuteAsync(Context(new MemoryStream()), async given =>
        {
            await given.HeaderOutput!.WriteAsync(Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nCache-Control: max-age=600\r\n\r\n"));
            await given.Output.WriteAsync("fetched-with-k"u8.ToArray());
            return TransferResult.Success(14) with
            {
                Report = new TransferReport { ResponseCode = 200, ResponseHeaders = [new("Cache-Control", "max-age=600")] },
            };
        });

    /// <summary>True when the request was not answered from the cache.</summary>
    private static async Task<bool> ReachesOriginAsync(ExtensionOptionValues values)
    {
        var reached = false;
        await HttpCacheExtension.HookFor(values)!.ExecuteAsync(Context(new MemoryStream()), given =>
        {
            reached = true;
            return ValueTask.FromResult(TransferResult.Success(0));
        });
        return reached;
    }

    private static TransferContext Context(Stream output) => new()
    {
        Url = CurlUrl.Parse("https://127.0.0.1:47001/cache/k1"),
        Output = output,
        HeaderOutput = new MemoryStream(),
        Http = new HttpRequestOptions(),
        TimeProvider = new FixedTimeProvider(Noon.AddSeconds(1)),
    };
}
