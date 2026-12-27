using System.Security.Cryptography;
using System.Text;
using Curl.Extended.Protocol.OciRegistry.Client;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extended.Protocol.OciRegistry;

/// <summary>
/// Fitness finding EXT-284 (BL-7181): a blob push follows the redirect a registry answers its <c>HEAD</c> with, as a
/// registry that keeps its blobs in object storage does (OCI Distribution Specification 1.1, "Checking if content exists").
/// </summary>
[TestClass]
public sealed class FitnessExt284Tests
{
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

    private static async Task<TransferResult> PushAsync(SequenceConnector connector, HttpRequestOptions http)
    {
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("oci://registry.example/alpine@" + Digest),
            Output = new MemoryStream(),
            Upload = new MemoryStream(Blob),
            Http = http,
        };

        return await new OciRegistryProtocolHandler(connector).ExecuteAsync(context);
    }
}
