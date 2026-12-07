using System.Security.Cryptography;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.Dpop.UnitTests;

/// <summary>Checks that <c>--dpop</c> is refused, naming it, on the cloud-storage schemes, which sign their own requests (ADR-1556, EXT-162).</summary>
[TestClass]
public sealed class DpopStorageSchemeRefusalTests
{
    [TestMethod]
    [DataRow("s3://bkt/k")]
    [DataRow("gs://bkt/k")]
    [DataRow("az://acct/ctr/k")]
    [DataRow("abfs://fs@acct/k")]
    [DataRow("abfss://fs@acct/k")]
    [DataRow("OCI://registry.example/repo:t")]
    public async Task ExecuteAsync_ACloudStorageScheme_FailsWithExit2NamingDpopAndSendsNothing(string url)
    {
        var directory = Directory.CreateTempSubdirectory("dpop-").FullName;
        try
        {
            var keyFile = Path.Combine(directory, "key.pem");
            using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            File.WriteAllText(keyFile, ecdsa.ExportECPrivateKeyPem());
            var reached = false;
            TransferContext context = new() { Url = CurlUrl.Parse(url), Output = new MemoryStream(), Http = new HttpRequestOptions() };

            var result = await new DpopTransferHook(keyFile).ExecuteAsync(context, _ =>
            {
                reached = true;
                return ValueTask.FromResult(TransferResult.Success(0));
            });

            Assert.IsFalse(reached);
            Assert.AreEqual(CurlExitCode.FailedInit, result.ExitCode);
            StringAssert.StartsWith(result.ErrorMessage, $"--dpop cannot be used with {context.Url.Scheme}://");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
