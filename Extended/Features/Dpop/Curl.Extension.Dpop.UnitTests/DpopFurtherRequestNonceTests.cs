using System.Security.Cryptography;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.Dpop.UnitTests;

/// <summary>A further request's proof carries the nonce of its HTTP origin, whatever scheme the transfer's URL names (RFC 9449 §9, ADR-1888).</summary>
[TestClass]
public sealed class DpopFurtherRequestNonceTests
{
    [TestMethod]
    [DataRow("signalr://a.example/hub", "ws://a.example/hub")]
    [DataRow("signalrs://a.example:444/hub", "https://a.example:444/elsewhere/negotiate")]
    public async Task ExecuteAsync_AFurtherRequestToTheTransfersHttpOrigin_CarriesTheNonceThatOriginSent(string url, string furtherUrl)
    {
        var directory = Directory.CreateTempSubdirectory("dpop-").FullName;
        try
        {
            var keyFile = Path.Combine(directory, "key.pem");
            using (var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256))
            {
                await File.WriteAllTextAsync(keyFile, ecdsa.ExportECPrivateKeyPem());
            }

            var context = new TransferContext { Url = CurlUrl.Parse(url), Output = new MemoryStream(), Http = new HttpRequestOptions() };
            var proofs = new List<string>();

            await new DpopTransferHook(keyFile).ExecuteAsync(context, request =>
            {
                var further = request.SignedHeadersFor("GET", CurlUrl.Parse(furtherUrl), request.Http!.Headers);
                proofs.Add(further.Single(header => header.StartsWith("DPoP: ", StringComparison.Ordinal))[6..]);
                List<KeyValuePair<string, string>> headers = [new("DPoP-Nonce", "n-1"), new("WWW-Authenticate", "DPoP error=\"use_dpop_nonce\"")];
                return ValueTask.FromResult(TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = 401, ResponseHeaders = headers } });
            });

            Assert.HasCount(2, proofs);
            Assert.AreEqual("n-1", DpopProofTests.Decode(proofs[1].Split('.')[1]).GetProperty("nonce").GetString());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
