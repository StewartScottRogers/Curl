using Curl.Extended.Protocol.OciRegistry.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.OciRegistry;

/// <summary>EXT-253 (ADR-1775): <c>--max-filesize</c> ends an <c>oci://</c> pull with exit 63.</summary>
[TestClass]
public sealed class FitnessExt253Tests
{
    [TestMethod]
    public async Task ExecuteAsync_ManifestLongerThanMaxFileSize_FailsWithExit63AndWritesNothing()
    {
        OciRegistryProtocolHandler handler = new(new SequenceConnector(SequenceConnector.Respond("200 OK", """{"schemaVersion":2}""")));
        MemoryStream output = new();

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("oci://reg.example/alpine:3"), Output = output, MaxFileSize = 2 });

        Assert.AreEqual((CurlExitCode.FilesizeExceeded, "Maximum file size exceeded", 0L), (result.ExitCode, result.ErrorMessage, output.Length));
    }
}
