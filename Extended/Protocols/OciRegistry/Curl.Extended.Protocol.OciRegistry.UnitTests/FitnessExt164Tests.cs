using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;
using System.Text;
using Curl.Extended.Protocol.OciRegistry.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.OciRegistry;

/// <summary>
/// Pins fitness finding EXT-164 (BL-6521): an <c>oci://</c> pull honours <c>--proto-redir</c> and <c>--max-redirs</c> on
/// the redirect a registry answers a manifest or a blob with, with the exit codes and messages the https path gives.
/// </summary>
[TestClass]
public sealed class FitnessExt164Tests
{
    private const string Digest = "sha256:2c26b46b68ffc68ff99b453c1d30413413422d706483bfa0f98a5e886266e7ae";
    private const string RedirectToHttp = "302 Found\r\nLocation: http://storage.example/caught";

    [TestMethod]
    public async Task ExecuteAsync_ManifestRedirectToHttpWithProtoRedirHttpsOnly_FailsWithProtocolDisabledInRedirect()
    {
        var connector = new SequenceConnector(SequenceConnector.Respond(RedirectToHttp));

        var result = await PullAsync(connector, "oci://reg.example/alpine:t", new HttpRequestOptions { AllowedRedirectSchemes = new HashSet<string> { "https" } });

        Assert.AreEqual(CurlExitCode.UnsupportedProtocol, result.ExitCode);
        Assert.AreEqual("Protocol \"http\" is disabled (in redirect)", result.ErrorMessage);
        Assert.AreEqual(1, connector.Targets.Count);
    }

    [TestMethod]
    public async Task ExecuteAsync_BlobRedirectToHttpWithProtoRedirHttpsOnly_FailsWithProtocolDisabledInRedirect()
    {
        var connector = new SequenceConnector(SequenceConnector.Respond(RedirectToHttp));

        var result = await PullAsync(connector, "oci://reg.example/alpine@" + Digest, new HttpRequestOptions { AllowedRedirectSchemes = new HashSet<string> { "https" } });

        Assert.AreEqual(CurlExitCode.UnsupportedProtocol, result.ExitCode);
        Assert.AreEqual("Protocol \"http\" is disabled (in redirect)", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_RedirectWithMaxRedirsZero_FailsWithTooManyRedirects()
    {
        var connector = new SequenceConnector(SequenceConnector.Respond("307 Temporary Redirect\r\nLocation: https://storage.example/blob"));

        var result = await PullAsync(connector, "oci://reg.example/alpine@" + Digest, new HttpRequestOptions { MaxRedirects = 0 });

        Assert.AreEqual(CurlExitCode.TooManyRedirects, result.ExitCode);
        Assert.AreEqual("Maximum (0) redirects followed", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_RedirectsWithMaxRedirsMinusOne_AreNotLimited()
    {
        var connections = Enumerable.Range(0, 60)
            .Select(_ => SequenceConnector.Respond("308 Permanent Redirect\r\nLocation: /again"))
            .Append(SequenceConnector.Respond("200 OK", "{}"))
            .ToArray();

        var result = await PullAsync(new SequenceConnector(connections), "oci://reg.example/alpine:t", new HttpRequestOptions { MaxRedirects = -1 });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_RedirectToHttpWithoutRedirectOptions_StillFollowsAsCurlDoesByDefault()
    {
        var connector = new SequenceConnector(SequenceConnector.Respond(RedirectToHttp), SequenceConnector.Respond("200 OK", "{}"));

        var result = await PullAsync(connector, "oci://reg.example/alpine:t", null);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(new ConnectTarget("storage.example", 80, false), connector.Targets[1]);
    }

    [TestMethod]
    public void AllowsRedirectTo_DefaultAndGivenSets_FollowCurlsRules()
    {
        Assert.IsTrue(new HttpRequestOptions().AllowsRedirectTo("HTTP"));
        Assert.IsTrue(new HttpRequestOptions().AllowsRedirectTo("ftps"));
        Assert.IsFalse(new HttpRequestOptions().AllowsRedirectTo("file"));
        Assert.IsFalse(new HttpRequestOptions { AllowedRedirectSchemes = new HashSet<string> { "https" } }.AllowsRedirectTo("http"));
        Assert.IsTrue(new HttpRequestOptions { AllowedRedirectSchemes = new HashSet<string> { "https" } }.AllowsRedirectTo("HTTPS"));
    }

    private static async Task<TransferResult> PullAsync(SequenceConnector connector, string url, HttpRequestOptions? http)
    {
        using var output = new MemoryStream();
        return await new OciRegistryProtocolHandler(connector).ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse(url), Output = output, Http = http });
    }
}
