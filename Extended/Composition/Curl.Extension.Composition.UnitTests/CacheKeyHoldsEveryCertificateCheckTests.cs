using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Description;
using Curl.Extension.HttpCache;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extension.Composition;

/// <summary>
/// Checks that <c>--cache-dir</c> knows every certificate check the catalogue holds (EXT-357, ADR-2060): a stored response
/// never answers a request that gives a check it was not fetched under, so a new check cannot be forgotten.
/// </summary>
[TestClass]
public sealed class CacheKeyHoldsEveryCertificateCheckTests
{
    [TestMethod]
    public async Task EveryOptionThatActivatesACertificateCheck_IsAskedOfTheServerDespiteAStoredResponse()
    {
        ExtensionOption[] checks = [.. ExtensionDescriptionCatalogue.Entries.SelectMany(static description => description.Options).Where(ActivatesACheck)];

        Assert.HasCount(ExtensionCertificateCheckHookCatalogue.Entries.Count, checks);
        foreach (ExtensionOption check in checks)
        {
            string directory = Directory.CreateTempSubdirectory("cache-checks-").FullName;
            try
            {
                await ReachesServerAsync(Given((HttpCacheExtension.Option, directory)));
                Assert.IsFalse(await ReachesServerAsync(Given((HttpCacheExtension.Option, directory))), "the response is stored");
                Assert.IsTrue(await ReachesServerAsync(Given((HttpCacheExtension.Option, directory), (check, "127.0.0.1:9"))), check.Name);
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private static bool ActivatesACheck(ExtensionOption option) =>
        ExtensionCertificateCheckHookCatalogue.Entries.Any(activator => activator(Given((option, "127.0.0.1:9"))) is not null);

    private static ExtensionOptionValues Given(params (ExtensionOption Option, string Value)[] options) =>
        new(options.ToDictionary(static given => given.Option.Name, static given => given.Value));

    private static async Task<bool> ReachesServerAsync(ExtensionOptionValues values)
    {
        bool reached = false;
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("https://localhost/x"),
            Output = new MemoryStream(),
            HeaderOutput = new MemoryStream(),
            Http = new HttpRequestOptions(),
        };
        await HttpCacheExtension.HookFor(values)!.ExecuteAsync(context, async given =>
        {
            reached = true;
            await given.HeaderOutput!.WriteAsync(Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nCache-Control: max-age=3600\r\n\r\n"));
            await given.Output.WriteAsync("body"u8.ToArray());
            return TransferResult.Success(4) with
            {
                Report = new TransferReport { ResponseCode = 200, ResponseHeaders = [new("Cache-Control", "max-age=3600")] },
            };
        });
        return reached;
    }
}
