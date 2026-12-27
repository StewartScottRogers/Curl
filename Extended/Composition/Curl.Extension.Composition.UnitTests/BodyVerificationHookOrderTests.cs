using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.Composition;

/// <summary>
/// BL-7463 (ADR-2004): <c>--checksum</c> and <c>--sigstore-bundle</c> judge the file that is written, not the parts
/// <c>--segments</c> or the blocks <c>--zsync</c> fetches, so a server cannot have each part pass and the joined file differ.
/// </summary>
[TestClass]
public sealed class BodyVerificationHookOrderTests
{
    private static readonly byte[] Artifact = Encoding.ASCII.GetBytes("body-from-W1");

    [TestMethod]
    [DataRow("checksum=sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", "ChecksumTransferHook")]
    [DataRow("sigstore-bundle=bundle.json sigstore-key=key.pub sigstore-trusted-root=root.json", "SigstoreTransferHook")]
    public void Catalogue_AVerifierWithSegments_RunsOutsideTheSegments(string options, string hook)
    {
        var values = new ExtensionOptionValues($"segments=2 {options}".Split(' ').Select(option => option.Split('=')).ToDictionary(pair => pair[0], pair => pair[1]));

        var names = TransferHooks.ActivatedBy(values, ExtensionTransferHookCatalogue.Entries).Hooks.Select(activated => activated.GetType().Name).ToArray();

        CollectionAssert.AreEqual(new[] { hook, "SegmentedDownloadTransferHook" }, names, string.Join(",", names));
    }

    [TestMethod]
    [DataRow(1, CurlExitCode.Ok, DisplayName = "the file the digest names, in two segments")]
    [DataRow(2, CurlExitCode.BadContentEncoding, DisplayName = "that file twice, each segment being the whole of it")]
    public async Task Catalogue_ChecksumWithSegments_JudgesTheJoinedFile(int copies, CurlExitCode expected)
    {
        var served = Enumerable.Repeat(Artifact, copies).SelectMany(copy => copy).ToArray();
        var values = new ExtensionOptionValues(new Dictionary<string, string> { ["checksum"] = "sha256:" + Convert.ToHexStringLower(SHA256.HashData(Artifact)), ["segments"] = "2" });
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("http://127.0.0.1:27020/file"),
            Output = new MemoryStream(),
            Http = new Curl.Protocol.Abstractions.HttpRequestOptions(),
        };

        var result = await TransferHooks.ActivatedBy(values, ExtensionTransferHookCatalogue.Entries).Around(new RangeServer(served)).ExecuteAsync(context);

        Assert.AreEqual(expected, result.ExitCode, result.ErrorMessage);
        CollectionAssert.AreEqual(served, ((MemoryStream)context.Output).ToArray());
    }

    /// <summary>Stands in for curl's HTTP handler in front of a server that answers each byte range with its part of <paramref name="file" />.</summary>
    private sealed class RangeServer(byte[] file) : IProtocolHandler
    {
        public IReadOnlyCollection<string> SupportedSchemes => ["http"];

        public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            var range = context.Http!.Headers.Single(header => header.StartsWith("Range: bytes=", StringComparison.Ordinal))["Range: bytes=".Length..].Split('-');
            var first = int.Parse(range[0], CultureInfo.InvariantCulture);
            var last = int.Parse(range[1], CultureInfo.InvariantCulture);
            await context.Output.WriteAsync(file.AsMemory(first..(last + 1)), context.CancellationToken);
            var report = new TransferReport
            {
                ResponseCode = 206,
                ResponseHeaders = [new("ETag", "\"v1\""), new("Content-Range", $"bytes {first}-{last}/{file.Length}")],
            };
            return TransferResult.Success(last - first + 1) with { Report = report };
        }
    }
}
