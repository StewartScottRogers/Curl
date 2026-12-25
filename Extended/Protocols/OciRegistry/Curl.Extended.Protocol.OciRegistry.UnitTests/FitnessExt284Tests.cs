using System.Net;
using System.Security.Cryptography;
using System.Text;
using Curl.Extended.Protocol.OciRegistry.Client;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extended.Protocol.OciRegistry;

/// <summary>
/// Fitness finding EXT-284 (BL-7181): a blob push follows the redirect a registry answers its <c>HEAD</c> with, as a
/// registry that keeps its blobs in object storage does (OCI Distribution Specification 1.1, "Checking if content exists"), and
/// a 307 or 308 of the upload itself, never giving another origin the token or <c>-u</c>'s credentials (ADR-1875).
/// </summary>
[TestClass]
public sealed class FitnessExt284Tests
{
    private const string Challenge = "401 Unauthorized\r\nWWW-Authenticate: Bearer realm=\"https://auth.example/token\"";

    private static readonly byte[] Blob = "layer"u8.ToArray();

    private static readonly string Digest = "sha256:" + Convert.ToHexStringLower(SHA256.HashData("layer"u8));

    [TestMethod]
    public async Task ExecuteAsync_HeadRedirectedToStorageThatHasTheBlob_SkipsThePush()
    {
        var connector = new SequenceConnector(
            SequenceConnector.Respond("307 Temporary Redirect\r\nLocation: http://storage.example/b"),
            SequenceConnector.Respond("200 OK"));

        var result = await PushAsync(connector, new HttpRequestOptions());

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        StringAssert.StartsWith(connector[0].Written, $"HEAD /v2/alpine/blobs/{Digest} HTTP/1.1\r\n");
        StringAssert.StartsWith(connector[1].Written, "HEAD /b HTTP/1.1\r\n");
        Assert.AreEqual("storage.example", connector.Targets[1].Host);
        Assert.HasCount(2, connector.Targets);
    }

    [TestMethod]
    public async Task ExecuteAsync_HeadRedirectedToStorageThatLacksTheBlob_UploadsIt()
    {
        var connector = new SequenceConnector(
            SequenceConnector.Respond("307 Temporary Redirect\r\nLocation: http://storage.example/b"),
            SequenceConnector.Respond("404 Not Found"),
            SequenceConnector.Respond("202 Accepted\r\nLocation: /v2/alpine/blobs/uploads/1"),
            SequenceConnector.Respond("201 Created"));

        var result = await PushAsync(connector, new HttpRequestOptions());

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        StringAssert.StartsWith(connector[3].Written, "PUT /v2/alpine/blobs/uploads/1?digest=");
    }

    [TestMethod]
    public async Task ExecuteAsync_HeadRedirectedPastMaxRedirs_FailsWithExit47()
    {
        var connector = new SequenceConnector(SequenceConnector.Respond("307 Temporary Redirect\r\nLocation: http://storage.example/b"));

        var result = await PushAsync(connector, new HttpRequestOptions { MaxRedirects = 0 });

        Assert.AreEqual(CurlExitCode.TooManyRedirects, result.ExitCode);
    }

    [TestMethod]
    [DataRow("307 Temporary Redirect")]
    [DataRow("308 Permanent Redirect")]
    public async Task ExecuteAsync_UploadRedirected_SendsTheSameMethodAndBodyToTheTarget(string redirect)
    {
        var connector = new SequenceConnector(
            SequenceConnector.Respond("404 Not Found"),
            SequenceConnector.Respond(redirect + "\r\nLocation: http://upload.example/start/"),
            SequenceConnector.Respond("202 Accepted\r\nLocation: session/1"),
            SequenceConnector.Respond(redirect + "\r\nLocation: http://storage.example/put"),
            SequenceConnector.Respond("201 Created"));

        var result = await PushAsync(connector, new HttpRequestOptions());

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        StringAssert.StartsWith(connector[2].Written, "POST /start/ HTTP/1.1\r\n");
        StringAssert.StartsWith(connector[3].Written, "PUT /start/session/1?digest=");
        StringAssert.StartsWith(connector[4].Written, "PUT /put HTTP/1.1\r\n");
        StringAssert.EndsWith(connector[4].Written, "\r\n\r\nlayer");
        StringAssert.Contains(connector[4].Written, "Content-Type: application/octet-stream\r\n");
    }

    [TestMethod]
    [DataRow("301 Moved Permanently")]
    [DataRow("302 Found")]
    [DataRow("303 See Other")]
    public async Task ExecuteAsync_UploadAnsweredWithAGetRedirect_Fails(string redirect)
    {
        var connector = new SequenceConnector(
            SequenceConnector.Respond("404 Not Found"),
            SequenceConnector.Respond(redirect + "\r\nLocation: http://upload.example/start/"));

        var result = await PushAsync(connector, new HttpRequestOptions());

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.HasCount(2, connector.Targets);
    }

    [TestMethod]
    public async Task ExecuteAsync_ManifestPutRedirected_IsFollowed()
    {
        var connector = new SequenceConnector(
            SequenceConnector.Respond("307 Temporary Redirect\r\nLocation: http://storage.example/m"),
            SequenceConnector.Respond("201 Created"));

        var result = await PushAsync(connector, new HttpRequestOptions(), "oci://registry.example/alpine:latest", "{}"u8.ToArray());

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        StringAssert.StartsWith(connector[1].Written, "PUT /m HTTP/1.1\r\n");
    }

    [TestMethod]
    public async Task ExecuteAsync_RedirectsAfterTheToken_GiveAnotherOriginNoCredentials()
    {
        var connector = new SequenceConnector(
            SequenceConnector.Respond(Challenge),
            SequenceConnector.Respond("200 OK", """{"token":"t0k"}"""),
            SequenceConnector.Respond("404 Not Found"),
            SequenceConnector.Respond("307 Temporary Redirect\r\nLocation: https://storage.example/start"),
            SequenceConnector.Respond("202 Accepted\r\nLocation: /session/1"),
            SequenceConnector.Respond("307 Temporary Redirect\r\nLocation: /put"),
            SequenceConnector.Respond("201 Created"));

        var result = await PushAsync(connector, new HttpRequestOptions(), credentials: new NetworkCredential("u", "p"));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        foreach (var index in new[] { 4, 5, 6 })
        {
            Assert.AreEqual("storage.example", connector.Targets[index].Host);
            Assert.IsFalse(connector[index].Written.Contains("Authorization:", StringComparison.Ordinal));
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadTargetOnAnotherOriginAnswers401_AsksItsRealmForNothing()
    {
        var connector = new SequenceConnector(
            SequenceConnector.Respond("404 Not Found"),
            SequenceConnector.Respond("202 Accepted\r\nLocation: https://storage.example/session/1"),
            SequenceConnector.Respond(Challenge));

        var result = await PushAsync(connector, new HttpRequestOptions(), credentials: new NetworkCredential("u", "p"));

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        Assert.HasCount(3, connector.Targets);
    }

    private static async Task<TransferResult> PushAsync(
        SequenceConnector connector, HttpRequestOptions http, string? url = null, byte[]? content = null, NetworkCredential? credentials = null)
    {
        var context = new TransferContext
        {
            Url = CurlUrl.Parse(url ?? "oci://registry.example/alpine@" + Digest),
            Output = new MemoryStream(),
            Upload = new MemoryStream(content ?? Blob),
            Credentials = credentials,
            Http = http,
        };

        return await new OciRegistryProtocolHandler(connector).ExecuteAsync(context);
    }
}
