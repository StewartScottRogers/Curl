using Curl.Api.Info;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Engine;

/// <summary>
/// Pins the scheme a transfer <see cref="RoutingFtpProtocolHandler" /> forwards through an HTTP
/// proxy reports. Real curl 8.22.0 prints <c>5|http</c> for
/// <c>curl -s -x http://nonexistent.invalid:1 -w "%{exitcode}|%{scheme}" ftp://example.test/</c>,
/// and <c>http</c> for a forwarded transfer the proxy answers (measured, BL-6098).
/// </summary>
[TestClass]
public sealed class RoutingFtpProtocolHandlerSchemeTests
{
    private const string FtpUrl = "ftp://example.test/";

    private const long CurlProtoHttp = 1;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ExecuteAsync_ForwardedToAnUnresolvedProxy_ReportsSchemeHttp()
    {
        TransferResult unresolved = TransferResult.Failure(CurlExitCode.CouldntResolveProxy, "Could not resolve proxy: nonexistent.invalid");
        RoutingFtpProtocolHandler handler = new(new FixedResultHandler(unresolved), new FixedResultHandler(TransferResult.Success(0)));

        TransferResult result = await handler.ExecuteAsync(ForwardedContext());
        string? scheme = TransferInfoFromReport.RequestSchemeOf(FtpUrl, result);

        Diagnostics.Assert("exit code and scheme", "5|http", $"{(int)result.ExitCode}|{scheme}");
        Assert.AreEqual(CurlExitCode.CouldntResolveProxy, result.ExitCode);
        Assert.AreEqual("http", scheme);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ExecuteAsync_Forwarded_TheInfoAnswersHttpAndItsProtocolBit(bool hasReport)
    {
        TransferResult performed = TransferResult.Success(0) with { Report = hasReport ? new TransferReport() : null };
        RoutingFtpProtocolHandler handler = new(new FixedResultHandler(performed), new FixedResultHandler(TransferResult.Success(0)));

        TransferResult result = await handler.ExecuteAsync(ForwardedContext());
        TransferInfo info = TransferInfoFromReport.Of(result, FtpUrl, fileTimeRequested: false, TimeProvider.System);

        Diagnostics.Assert("scheme and protocol", "http|1", $"{info.Scheme}|{info.Protocol}");
        Assert.AreEqual("http", info.Scheme);
        Assert.AreEqual(CurlProtoHttp, info.Protocol);
    }

    [TestMethod]
    public async Task ExecuteAsync_NotForwarded_ReportsTheUrlsScheme()
    {
        RoutingFtpProtocolHandler handler = new(
            new FixedResultHandler(TransferResult.Success(0)),
            new FixedResultHandler(TransferResult.Failure(CurlExitCode.CouldntResolveHost, "x")));
        TransferContext context = new() { Url = CurlUrl.Parse(FtpUrl), Output = new MemoryStream() };

        TransferResult result = await handler.ExecuteAsync(context);
        string? scheme = TransferInfoFromReport.RequestSchemeOf(FtpUrl, result);

        Diagnostics.Assert("scheme", "ftp", scheme);
        Assert.IsNull(result.ConnectionScheme);
        Assert.AreEqual("ftp", scheme);
    }

    private static TransferContext ForwardedContext() => new()
    {
        Url = CurlUrl.Parse(FtpUrl),
        Output = new MemoryStream(),
        Http = new HttpRequestOptions { ForwardProxy = new ProxyEndpoint(ProxyKind.Http, "nonexistent.invalid", 1, null) },
    };

    private sealed class FixedResultHandler(TransferResult result) : IProtocolHandler
    {
        public IReadOnlyCollection<string> SupportedSchemes => ["ftp"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context) => ValueTask.FromResult(result);
    }
}
