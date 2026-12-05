using System.Security.Cryptography;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.Dpop.UnitTests;

/// <summary>
/// Pins that <c>--dpop</c> never adds an <c>Authorization: DPoP</c> header for <c>--oauth2-bearer</c> beside an
/// <c>Authorization</c> header <c>-H</c> gives: that header wins, so one field is sent (RFC 9110 §11.6.2, EXT-136).
/// </summary>
[TestClass]
public sealed class DpopAuthorizationHeaderConflictTests
{
    private string _directory = null!;
    private string _keyFile = null!;

    [TestInitialize]
    public void WriteKey()
    {
        _directory = Directory.CreateTempSubdirectory("dpop-").FullName;
        _keyFile = Path.Combine(_directory, "key.pem");
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        File.WriteAllText(_keyFile, ecdsa.ExportECPrivateKeyPem());
    }

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    [DataRow("Authorization: Bearer HDRTOK7")]
    [DataRow("authorization:Bearer HDRTOK7")]
    [DataRow("Authorization:")]
    [DataRow("Authorization;")]
    public async Task ExecuteAsync_ABearerTokenAndAnAuthorizationHeader_SendsOnlyTheHeaderAndBindsNoToken(string header)
    {
        var sent = await SentAsync(new HttpRequestOptions { BearerToken = "BTOK", Headers = [header] });

        Assert.AreEqual(1, sent.Headers.Count(name => name.StartsWith("Authorization", StringComparison.OrdinalIgnoreCase)));
        Assert.Contains(header, sent.Headers);
        Assert.AreEqual(1, sent.Headers.Count(name => name.StartsWith("DPoP: ", StringComparison.Ordinal)));
        var proof = sent.Headers.Single(name => name.StartsWith("DPoP: ", StringComparison.Ordinal))[6..];
        Assert.IsFalse(DpopProofTests.Decode(proof.Split('.')[1]).TryGetProperty("ath", out _));
    }

    [TestMethod]
    public async Task ExecuteAsync_ABearerTokenAndAHeaderOnlyNamedLikeAuthorization_StillSendsTheDpopToken()
    {
        var sent = await SentAsync(new HttpRequestOptions { BearerToken = "BTOK", Headers = ["X-Authorization: x"] });

        Assert.Contains("Authorization: DPoP BTOK", sent.Headers);
    }

    private async Task<HttpRequestOptions> SentAsync(HttpRequestOptions http)
    {
        HttpRequestOptions? sent = null;
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("https://a.example/a"),
            Output = new MemoryStream(),
            Http = http,
            TimeProvider = TimeProvider.System,
        };

        var result = await new DpopTransferHook(_keyFile).ExecuteAsync(context, request =>
        {
            sent = request.Http;
            return ValueTask.FromResult(TransferResult.Success(0));
        });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        return sent!;
    }
}
