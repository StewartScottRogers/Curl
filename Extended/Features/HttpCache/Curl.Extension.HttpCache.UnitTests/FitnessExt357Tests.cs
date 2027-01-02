using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.HttpCache;

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>
/// Fitness finding EXT-357 (BL-7730, ADR-2060): a stored response answers only a request that asks for the certificate checks
/// it was fetched under, since an answer from the cache opens no connection for a check to judge.
/// </summary>
[TestClass]
public sealed class FitnessExt357Tests
{
    private static readonly DateTimeOffset Noon = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory() => _directory = Directory.CreateTempSubdirectory("httpcache-ext357-").FullName;

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    [DataRow("mldsa-verify", "")]
    [DataRow("require-sct", "ll.json")]
    [DataRow("dane", "127.0.0.1:9")]
    public async Task ExecuteAsync_ACheckTheStoredResponseWasNotFetchedUnder_IsAskedOfTheServer(string option, string value)
    {
        Assert.IsTrue(await ReachesServerAsync(new ExtensionTlsTrust()), "the first request stores");
        Assert.IsFalse(await ReachesServerAsync(new ExtensionTlsTrust()), "its repeat hits");

        Assert.IsTrue(await ReachesServerAsync(new ExtensionTlsTrust(), (option, value)), "the check is not skipped");
        Assert.IsFalse(await ReachesServerAsync(new ExtensionTlsTrust(), (option, value)), "a response that passed it answers the same check");
    }

    [TestMethod]
    public async Task ExecuteAsync_ACheckWithAnotherValue_IsAskedOfTheServer()
    {
        await ReachesServerAsync(new ExtensionTlsTrust(), ("require-sct", "a.json"));

        Assert.IsTrue(await ReachesServerAsync(new ExtensionTlsTrust(), ("require-sct", "b.json")));
    }

    [TestMethod]
    public async Task ExecuteAsync_EachOfCurlsOwnCertificateChecks_IsAskedOfTheServer()
    {
        await ReachesServerAsync(new ExtensionTlsTrust());
        ExtensionTlsTrust[] others =
        [
            new(RevocationCheckBestEffort: true),
            new(RequiresCertificateStatus: true),
            new(CertificateRevocationListFile: "x.crl"),
            new(ProxyCertificateRevocationListFile: "x.crl"),
        ];

        foreach (var trust in others)
        {
            Assert.IsTrue(await ReachesServerAsync(trust), trust.ToString());
        }
    }

    /// <summary>Runs a cacheable request and says whether it went to the server, which answers it.</summary>
    private async Task<bool> ReachesServerAsync(ExtensionTlsTrust trust, params (string Option, string Value)[] checks)
    {
        var options = new Dictionary<string, string> { [HttpCacheExtension.Option.Name] = Path.Combine(_directory, "cache") };
        foreach (var (option, value) in checks)
        {
            options[option] = value;
        }

        var reached = false;
        await HttpCacheExtension.HookFor(new ExtensionOptionValues(options, trust))!.ExecuteAsync(Context(), async given =>
        {
            reached = true;
            await given.HeaderOutput!.WriteAsync(Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nCache-Control: max-age=60\r\n\r\n"));
            await given.Output.WriteAsync("body"u8.ToArray());
            return TransferResult.Success(4) with
            {
                Report = new TransferReport { ResponseCode = 200, ResponseHeaders = [new("Cache-Control", "max-age=60")] },
            };
        });
        return reached;
    }

    private static TransferContext Context() => new()
    {
        Url = CurlUrl.Parse("https://localhost:47001/x"),
        Output = new MemoryStream(),
        HeaderOutput = new MemoryStream(),
        Http = new HttpRequestOptions(),
        TimeProvider = new FixedTimeProvider(Noon),
    };
}
