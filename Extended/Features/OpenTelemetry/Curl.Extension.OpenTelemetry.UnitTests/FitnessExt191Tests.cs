using Curl.Extension.OpenTelemetry.Otlp;

namespace Curl.Extension.OpenTelemetry.UnitTests;

/// <summary>
/// EXT-191: the <c>--otel-endpoint</c> export asks curl's connector to verify the collector's certificate even when the
/// transfer was given <c>-k</c>, so an untrusted collector is never sent the span (ADR-1134, ADR-1601).
/// </summary>
[TestClass]
public sealed class FitnessExt191Tests
{
    [TestMethod]
    [DataRow("https://127.0.0.1:27013/v1/traces", DisplayName = "an https collector")]
    [DataRow("http://127.0.0.1:27013/v1/traces", DisplayName = "an http collector")]
    public async Task ExportAsync_AnyEndpoint_AsksForTheServerToBeCheckedWhateverInsecureSays(string endpoint)
    {
        var connector = new RecordedConnector(new RecordedConnection("HTTP/1.1 200 OK\r\n\r\n"));

        _ = await new OtlpHttpExporter(connector).ExportAsync(endpoint, [], CancellationToken.None);

        Assert.IsTrue(connector.Target!.IgnoresInsecure);
    }

    [TestMethod]
    public async Task ExportAsync_ACollectorWhoseCertificateIsRefused_PostsNothingAndGivesWhy()
    {
        var connector = new RecordedConnector(ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "SSL certificate problem: self-signed certificate"));

        var failure = await new OtlpHttpExporter(connector).ExportAsync("https://127.0.0.1:27013/v1/traces", [], CancellationToken.None);

        Assert.AreEqual("could not connect to 127.0.0.1: SSL certificate problem: self-signed certificate", failure);
    }
}
