using System.Net;
using System.Security.Cryptography;
using System.Text;
using Curl.Extended.Protocol.OciRegistry.Http;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.OciRegistry.Client;

/// <summary>
/// Drives <c>oci://</c> pulls through fake connections: OCI Distribution Specification 1.1, "Pulling manifests" and
/// "Pulling blobs", with the Docker/Distribution token authentication specification's Bearer flow.
/// </summary>
[TestClass]
public sealed class OciRegistryProtocolHandlerTests
{
    private const string Manifest = """{"schemaVersion":2}""";
    private const string Challenge = "401 Unauthorized\r\nWWW-Authenticate: Bearer realm=\"https://auth.example/token\",service=\"reg\",scope=\"repository:alpine:pull\"";

    [TestMethod]
    public async Task ExecuteAsync_ManifestByTag_SendsGetWithManifestMediaTypesAndWritesBody()
    {
        var connector = new SequenceConnector(SequenceConnector.Respond("200 OK", Manifest));

        var (result, output) = await PullAsync(connector, "oci://reg.example/library/alpine:3.20");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(Manifest, output);
        Assert.AreEqual(Manifest.Length, result.BytesTransferred);
        StringAssert.StartsWith(connector[0].Written, "GET /v2/library/alpine/manifests/3.20 HTTP/1.1\r\n");
        Assert.Contains("Accept: " + OciRegistryProtocolHandler.ManifestMediaTypes + "\r\n", connector[0].Written);
        Assert.AreEqual(new ConnectTarget("reg.example", 443, true), connector.Targets[0]);
    }

    [TestMethod]
    public async Task ExecuteAsync_BlobByDigestOnPort_SendsBlobGetToThatPort()
    {
        var connector = new SequenceConnector(SequenceConnector.Respond("200 OK", "blob"));

        var (result, output) = await PullAsync(connector, "oci://reg.example:5000/alpine@" + Sha256Of("blob"));

        Assert.AreEqual("blob", output);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        StringAssert.StartsWith(connector[0].Written, "GET /v2/alpine/blobs/" + Sha256Of("blob") + " HTTP/1.1\r\n");
        Assert.Contains("Accept: */*\r\n", connector[0].Written);
        Assert.AreEqual(5000, connector.Targets[0].Port);
    }

    [TestMethod]
    public async Task ExecuteAsync_PathWithoutName_FailsAsMalformedUrl()
    {
        var (result, _) = await PullAsync(new SequenceConnector(), "oci://reg.example/");

        Assert.AreEqual(CurlExitCode.UrlMalformat, result.ExitCode);
        Assert.AreEqual(OciRegistryProtocolHandler.NoReferenceMessage, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_WithoutContext_Throws() =>
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await new OciRegistryProtocolHandler(new SequenceConnector()).ExecuteAsync(null!));

    [TestMethod]
    public async Task ExecuteAsync_Unauthorized_FetchesBearerTokenWithCredentialsAndRetries()
    {
        var connector = new SequenceConnector(
            SequenceConnector.Respond(Challenge),
            SequenceConnector.Respond("200 OK", """{"token":"t0k"}"""),
            SequenceConnector.Respond("200 OK", Manifest));

        var (result, output) = await PullAsync(connector, "oci://reg.example/alpine", new NetworkCredential("u", "p"));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(Manifest, output);
        StringAssert.StartsWith(connector[1].Written, "GET /token?service=reg&scope=repository%3Aalpine%3Apull HTTP/1.1\r\n");
        Assert.Contains("Authorization: Basic dTpw\r\n", connector[1].Written);
        Assert.AreEqual("auth.example", connector.Targets[1].Host);
        Assert.Contains("Authorization: Bearer t0k\r\n", connector[2].Written);
        Assert.DoesNotContain("Authorization", connector[0].Written);
    }

    [TestMethod]
    public async Task ExecuteAsync_TokenEndpointRefuses_FailsAsLoginDenied()
    {
        var connector = new SequenceConnector(SequenceConnector.Respond(Challenge), SequenceConnector.Respond("403 Forbidden"));

        var (result, _) = await PullAsync(connector, "oci://reg.example/alpine");

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        Assert.AreEqual("The token endpoint answered 403 without a token.", result.ErrorMessage);
        Assert.DoesNotContain("Authorization", connector[1].Written);
    }

    [TestMethod]
    public async Task ExecuteAsync_RegistryErrorWithControlCharacters_EscapesThem()
    {
        var connector = new SequenceConnector(SequenceConnector.Respond("401 Unauthorized", """{"errors":[{"code":"UNAUTHORIZED","message":"a\u001b\nb"}]}"""));

        var (result, _) = await PullAsync(connector, "oci://reg.example/alpine");

        Assert.AreEqual("The requested URL returned error: 401 (UNAUTHORIZED: a\\x1B\\x0Ab)", result.ErrorMessage);
    }

    [TestMethod]
    [DataRow("401 Unauthorized")]
    [DataRow("401 Unauthorized\r\nWWW-Authenticate: Bearer realm=\"not a url\"")]
    public async Task ExecuteAsync_UnauthorizedWithoutUsableChallenge_FailsAsLoginDenied(string head)
    {
        var connector = new SequenceConnector(SequenceConnector.Respond(head, """{"errors":[{"code":"UNAUTHORIZED","message":"authentication required"}]}"""));

        var (result, _) = await PullAsync(connector, "oci://reg.example/alpine");

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        Assert.AreEqual("The requested URL returned error: 401 (UNAUTHORIZED: authentication required)", result.ErrorMessage);
        Assert.HasCount(1, connector.Targets);
    }

    [TestMethod]
    public async Task ExecuteAsync_BasicChallengeLineBeforeBearer_AsksTheBearerRealmForAToken()
    {
        var connector = new SequenceConnector(
            SequenceConnector.Respond("401 Unauthorized\r\nWWW-Authenticate: Basic realm=\"r\"\r\nWWW-Authenticate: Bearer realm=\"https://auth.example/token\",service=\"reg\""),
            SequenceConnector.Respond("200 OK", """{"token":"t0k"}"""),
            SequenceConnector.Respond("200 OK", "blob"));

        var (result, output) = await PullAsync(connector, "oci://reg.example/alpine@" + Sha256Of("blob"), new NetworkCredential("u", "p"));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("blob", output);
        Assert.Contains("GET /token?service=reg", connector[1].Written);
        Assert.Contains("Authorization: Bearer t0k", connector[2].Written);
    }

    [TestMethod]
    public async Task ExecuteAsync_ManifestUnknown_FailsWithTheRegistryError()
    {
        var connector = new SequenceConnector(SequenceConnector.Respond("404 Not Found", """{"errors":[{"code":"MANIFEST_UNKNOWN","message":"manifest unknown"}]}"""));

        var (result, output) = await PullAsync(connector, "oci://reg.example/alpine:nope");

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("The requested URL returned error: 404 (MANIFEST_UNKNOWN: manifest unknown)", result.ErrorMessage);
        Assert.IsEmpty(output);
    }

    [TestMethod]
    public async Task ExecuteAsync_BlobRedirect_FollowsLocationWithoutTheToken()
    {
        var connector = new SequenceConnector(
            SequenceConnector.Respond(Challenge),
            SequenceConnector.Respond("200 OK", """{"token":"t0k"}"""),
            SequenceConnector.Respond("307 Temporary Redirect\r\nLocation: https://storage.example/b?sig=1"),
            SequenceConnector.Respond("200 OK", "blob"));

        var (result, output) = await PullAsync(connector, "oci://reg.example/alpine@" + Sha256Of("blob"));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("blob", output);
        Assert.AreEqual("storage.example", connector.Targets[3].Host);
        StringAssert.StartsWith(connector[3].Written, "GET /b?sig=1 HTTP/1.1\r\n");
        Assert.DoesNotContain("Authorization", connector[3].Written);
    }

    [TestMethod]
    public async Task ExecuteAsync_RedirectWithRelativeLocation_ResolvesItAgainstTheRequest()
    {
        var connector = new SequenceConnector(SequenceConnector.Respond("302 Found\r\nLocation: /other"), SequenceConnector.Respond("200 OK", "x"));

        var (result, _) = await PullAsync(connector, "oci://reg.example/alpine@" + Sha256Of("x"));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        StringAssert.StartsWith(connector[1].Written, "GET /other HTTP/1.1\r\n");
        Assert.AreEqual("reg.example", connector.Targets[1].Host);
    }

    [TestMethod]
    public async Task ExecuteAsync_RedirectWithoutLocation_FailsAsWeirdServerReply()
    {
        var (result, _) = await PullAsync(new SequenceConnector(SequenceConnector.Respond("301 Moved")), "oci://reg.example/alpine");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("The registry answered 301 without a usable Location.", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_EndlessRedirects_StopsAtCurlsMaximum()
    {
        var connections = Enumerable.Range(0, 51)
            .Select(_ => SequenceConnector.Respond("308 Permanent Redirect\r\nLocation: /again"))
            .ToArray();

        var (result, _) = await PullAsync(new SequenceConnector(connections), "oci://reg.example/alpine");

        Assert.AreEqual(CurlExitCode.TooManyRedirects, result.ExitCode);
        Assert.AreEqual("Maximum (50) redirects followed", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectionFails_FailsWithTheExchangeError()
    {
        var (result, _) = await PullAsync(new SequenceConnector(new RecordedConnection(null)), "oci://reg.example/alpine");

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_BlobWhoseContentDoesNotMatchItsDigest_FailsAsWeirdServerReplyWritingNothing()
    {
        var digest = Sha256Of("expected");
        var connector = new SequenceConnector(SequenceConnector.Respond("200 OK", "tampered"));

        var (result, output) = await PullAsync(connector, "oci://reg.example/alpine@" + digest);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual($"The pulled content does not match its digest {digest}.", result.ErrorMessage);
        Assert.AreEqual(string.Empty, output);
    }

    [TestMethod]
    public async Task ExecuteAsync_RedirectedBlobWhoseContentDoesNotMatchItsDigest_FailsAsWeirdServerReply()
    {
        var connector = new SequenceConnector(
            SequenceConnector.Respond("307 Temporary Redirect\r\nLocation: https://storage.example/b"),
            SequenceConnector.Respond("200 OK", "tampered"));

        var (result, output) = await PullAsync(connector, "oci://reg.example/alpine@" + Sha256Of("expected"));

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(string.Empty, output);
    }

    [TestMethod]
    [DataRow("blob", CurlExitCode.Ok, "blob")]
    [DataRow("tampered", CurlExitCode.WeirdServerReply, "")]
    public async Task ExecuteAsync_BlobBySha512Digest_ChecksTheSha512Hash(string content, CurlExitCode expected, string expectedOutput)
    {
        var digest = "sha512:" + Convert.ToHexStringLower(SHA512.HashData(Encoding.UTF8.GetBytes("blob")));

        var (result, output) = await PullAsync(new SequenceConnector(SequenceConnector.Respond("200 OK", content)), "oci://reg.example/alpine@" + digest);

        Assert.AreEqual(expected, result.ExitCode);
        Assert.AreEqual(expectedOutput, output);
    }

    [TestMethod]
    public async Task ExecuteAsync_BlobByDigestOfAnUnrecognisedAlgorithm_WritesTheContentUnchecked()
    {
        var (result, output) = await PullAsync(new SequenceConnector(SequenceConnector.Respond("200 OK", "blob")), "oci://reg.example/alpine@multihash+base58:abc");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("blob", output);
    }

    [TestMethod]
    public async Task ExecuteAsync_ManifestByTag_IsNotCheckedAgainstAnyDigest()
    {
        var (result, output) = await PullAsync(new SequenceConnector(SequenceConnector.Respond("200 OK", "sha256 does not apply")), "oci://reg.example/alpine:1");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("sha256 does not apply", output);
    }

    [TestMethod]
    public async Task ExecuteAsync_DigestWithNoBlob_PullsTheManifestUnderThatDigest()
    {
        var connector = new SequenceConnector(
            SequenceConnector.Respond("404 Not Found", """{"errors":[{"code":"BLOB_UNKNOWN","message":"blob unknown"}]}"""),
            SequenceConnector.Respond("200 OK", Manifest));

        var (result, output) = await PullAsync(connector, "oci://reg.example/alpine@" + Sha256Of(Manifest));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(Manifest, output);
        StringAssert.StartsWith(connector[0].Written, "GET /v2/alpine/blobs/" + Sha256Of(Manifest) + " HTTP/1.1\r\n");
        StringAssert.StartsWith(connector[1].Written, "GET /v2/alpine/manifests/" + Sha256Of(Manifest) + " HTTP/1.1\r\n");
        Assert.Contains("Accept: " + OciRegistryProtocolHandler.ManifestMediaTypes + "\r\n", connector[1].Written);
    }

    [TestMethod]
    public async Task ExecuteAsync_DigestWithNoBlobAndATamperedManifest_FailsAsWeirdServerReply()
    {
        var connector = new SequenceConnector(SequenceConnector.Respond("404 Not Found"), SequenceConnector.Respond("200 OK", "tampered"));

        var (result, output) = await PullAsync(connector, "oci://reg.example/alpine@" + Sha256Of(Manifest));

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(string.Empty, output);
    }

    [TestMethod]
    public async Task ExecuteAsync_DigestWithNeitherBlobNorManifest_FailsWithTheBlobError()
    {
        var connector = new SequenceConnector(
            SequenceConnector.Respond("404 Not Found", """{"errors":[{"code":"BLOB_UNKNOWN","message":"blob unknown"}]}"""),
            SequenceConnector.Respond("404 Not Found", """{"errors":[{"code":"MANIFEST_UNKNOWN","message":"manifest unknown"}]}"""));

        var (result, _) = await PullAsync(connector, "oci://reg.example/alpine@" + Sha256Of(Manifest));

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("The requested URL returned error: 404 (BLOB_UNKNOWN: blob unknown)", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_DigestWithNoBlobAndAManifestError_FailsWithTheManifestError()
    {
        var connector = new SequenceConnector(
            SequenceConnector.Respond("404 Not Found"),
            SequenceConnector.Respond("403 Forbidden", """{"errors":[{"code":"DENIED","message":"no"}]}"""));

        var (result, _) = await PullAsync(connector, "oci://reg.example/alpine@" + Sha256Of(Manifest));

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        Assert.AreEqual("The requested URL returned error: 403 (DENIED: no)", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_DigestWhoseBlobPullFailsOtherThanNotFound_DoesNotAskForAManifest()
    {
        var connector = new SequenceConnector(SequenceConnector.Respond("500 Internal Server Error"));

        var (result, _) = await PullAsync(connector, "oci://reg.example/alpine@" + Sha256Of(Manifest));

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("The requested URL returned error: 500", result.ErrorMessage);
    }
    [TestMethod]
    public async Task ExecuteAsync_WithTransferEvents_HandsThemToEveryConnectionForVerbosesConnectionLines()
    {
        var connector = new SequenceConnector(
            SequenceConnector.Respond(Challenge), SequenceConnector.Respond("200 OK", """{"token":"t"}"""), SequenceConnector.Respond("200 OK", Manifest));
        var events = new ConnectionOpenedCapturingTransferEvents(NoTransferEvents.Instance);

        var result = await new OciRegistryProtocolHandler(connector).ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse("oci://reg.example/alpine:3.20"), Output = new MemoryStream(), Events = events });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.HasCount(3, connector.Targets);
        Assert.IsTrue(connector.Targets.TrueForAll(target => ReferenceEquals(events, target.Events)));
    }

    [TestMethod]
    public async Task ExecuteAsync_FailWithBodyMissingManifest_WritesTheErrorBodyAndExits22()
    {
        const string ErrorBody = """{"errors":[{"code":"MANIFEST_UNKNOWN","message":"manifest unknown"}]}""";

        var (result, output) = await PullWithFailModeAsync(HttpFailMode.FailWithBody, ErrorBody);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual(ErrorBody, output);
    }

    [TestMethod]
    public async Task ExecuteAsync_FailMissingManifest_WritesNothingAndExits22()
    {
        var (result, output) = await PullWithFailModeAsync(HttpFailMode.Fail, """{"errors":[{"code":"MANIFEST_UNKNOWN"}]}""");

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual(string.Empty, output);
    }

    private static async Task<(TransferResult Result, string Output)> PullWithFailModeAsync(HttpFailMode fail, string errorBody)
    {
        using var output = new MemoryStream();
        var result = await new OciRegistryProtocolHandler(new SequenceConnector(SequenceConnector.Respond("404 Not Found", errorBody))).ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse("oci://reg.example/alpine:none"), Output = output, Http = new Curl.Protocol.Abstractions.HttpRequestOptions { Fail = fail } });
        return (result, Encoding.UTF8.GetString(output.ToArray()));
    }

    private static string Sha256Of(string content) => "sha256:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));

    private static async Task<(TransferResult Result, string Output)> PullAsync(SequenceConnector connector, string url, NetworkCredential? credentials = null)
    {
        using var output = new MemoryStream();
        var result = await new OciRegistryProtocolHandler(connector).ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse(url), Output = output, Credentials = credentials });
        return (result, Encoding.UTF8.GetString(output.ToArray()));
    }
}
