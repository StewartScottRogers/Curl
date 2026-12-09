using Curl.Extension.OpenTelemetry.Otlp;
using Curl.Extension.OpenTelemetry.TraceContext;

namespace Curl.Extension.OpenTelemetry.UnitTests;

/// <summary>EXT-186: a storage scheme's span names the server contacted, and keeps an abfss filesystem name in <c>url.full</c> (ADR-1134, ADR-1587).</summary>
[TestClass]
public sealed class FitnessExt186Tests
{
    private static readonly TraceParent Sent = new("4bf92f3577b34da6a3ce929d0e0e4736", "00f067aa0ba902b7", "01");

    [TestMethod]
    public void For_AnS3TransferThatContactedAnEndpoint_NamesTheEndpointNotTheBucket()
    {
        var result = TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = 200, ServerHost = "127.0.0.1", ServerPort = 47001 } };

        var span = SpanOf("s3://bkt/k1", result);

        Assert.AreEqual(OtlpAttribute.String("server.address", "127.0.0.1"), span.Attributes[2]);
        Assert.AreEqual(OtlpAttribute.Int("server.port", 47001), span.Attributes[3]);
    }

    [TestMethod]
    public void For_AnAbfssTransfer_KeepsTheFilesystemNameAndNamesTheServiceHost()
    {
        var result = TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = 200, ServerHost = "acct.dfs.core.windows.net", ServerPort = 443 } };

        var span = SpanOf("abfss://myfilesystem@acct/k1", result);

        Assert.AreEqual(OtlpAttribute.String("url.full", "abfss://myfilesystem@acct/k1"), span.Attributes[1]);
        Assert.AreEqual(OtlpAttribute.String("server.address", "acct.dfs.core.windows.net"), span.Attributes[2]);
        Assert.AreEqual(OtlpAttribute.Int("server.port", 443), span.Attributes[3]);
    }

    [TestMethod]
    public void For_AnHttpTransferWithNoServerInItsReport_NamesTheUrlsHostAndPort()
    {
        var span = SpanOf("http://h:8080/p", TransferResult.Success(0));

        Assert.AreEqual(OtlpAttribute.String("server.address", "h"), span.Attributes[2]);
        Assert.AreEqual(OtlpAttribute.Int("server.port", 8080), span.Attributes[3]);
    }

    [TestMethod]
    [DataRow("abfss://myfilesystem@acct/k1", "abfss://myfilesystem@acct/k1", DisplayName = "abfss filesystem name")]
    [DataRow("abfs://fs@acct/k", "abfs://fs@acct/k", DisplayName = "abfs filesystem name")]
    [DataRow("abfss://fs:secret@acct/k", "abfss://REDACTED:REDACTED@acct/k", DisplayName = "abfss with a password is redacted")]
    [DataRow("https://u:pw@h/k", "https://REDACTED:REDACTED@h/k", DisplayName = "http user and password")]
    [DataRow("https://u@h/k", "https://REDACTED:REDACTED@h/k", DisplayName = "http user alone")]
    public void Redacted_UserInfo_KeepsOnlyAnAbfsFilesystemName(string url, string expected)
    {
        Assert.AreEqual(expected, OtlpHttpClientSpan.Redacted(url));
    }

    private static OtlpSpan SpanOf(string url, TransferResult result)
    {
        var context = new TransferContext { Url = CurlUrl.Parse(url), Output = Stream.Null, Http = new HttpRequestOptions() };
        return OtlpHttpClientSpan.For(Sent, context, result, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);
    }
}
