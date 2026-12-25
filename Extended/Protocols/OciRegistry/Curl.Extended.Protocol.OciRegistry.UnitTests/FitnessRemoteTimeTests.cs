using Curl.Extended.Protocol.OciRegistry.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.OciRegistry;

/// <summary>Pins that an <c>oci://</c> pull gives <c>-R</c> the <c>Last-Modified</c> time of the response that carried the content (BL-7313, ADR-1910).</summary>
[TestClass]
public sealed class FitnessRemoteTimeTests
{
    [TestMethod]
    [DataRow("\r\nLast-Modified: Wed, 01 Jan 2020 00:00:00 GMT", 1577836800L)]
    [DataRow("\r\nLast-Modified: Wed, 31 Dec 1969 23:59:59 GMT", null)]
    [DataRow("", null)]
    public async Task ExecuteAsync_Pull_GivesTheContentsLastModifiedTime(string header, long? expected)
    {
        var connector = new SequenceConnector(
            SequenceConnector.Respond("307 Temporary Redirect\r\nLast-Modified: Sat, 01 Jan 2000 00:00:00 GMT\r\nLocation: https://storage.example/m"),
            SequenceConnector.Respond("200 OK" + header, "{}"));

        var result = await new OciRegistryProtocolHandler(connector).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("oci://registry.example/alpine:latest"),
            Output = new MemoryStream(),
        });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(expected, result.SourceLastWriteUnixSeconds);
    }
}
