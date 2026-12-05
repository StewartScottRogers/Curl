using System.Text;
using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.Info;
using Curl.Api.Options;
using Curl.Api.Options.Authentication;
using Curl.Api.Options.Network;
using Curl.Api.Options.Proxy;
using Curl.Core;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Engine;

/// <summary>
/// Pins the scheme a transfer <see cref="RoutingFtpProtocolHandler" /> forwards through an HTTP
/// or HTTPS proxy reports. Real curl 8.22.0 prints <c>5|http</c> for
/// <c>curl -s -x http://nonexistent.invalid:1 -w "%{exitcode}|%{scheme}" ftp://example.test/</c>,
/// and <c>http</c> for a forwarded transfer the proxy answers (measured, BL-6098); with
/// <c>-x https://nonexistent.invalid:1</c> it prints <c>5|https</c>, and <c>https</c> for one the
/// proxy answers (measured, BL-6126).
/// </summary>
[TestClass]
public sealed class RoutingFtpProtocolHandlerSchemeTests
{
    private const string FtpUrl = "ftp://example.test/";

    private const long CurlProtoHttp = 1;

    private const long CurlProtoHttps = 2;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(ProxyKind.Http, "http")]
    [DataRow(ProxyKind.Http10, "http")]
    [DataRow(ProxyKind.Https, "https")]
    public async Task ExecuteAsync_ForwardedToAnUnresolvedProxy_ReportsTheSchemeSpokenToTheProxy(ProxyKind kind, string expected)
    {
        TransferResult unresolved = TransferResult.Failure(CurlExitCode.CouldntResolveProxy, "Could not resolve proxy: nonexistent.invalid");
        RoutingFtpProtocolHandler handler = new(new FixedResultHandler(unresolved), new FixedResultHandler(TransferResult.Success(0)));

        TransferResult result = await handler.ExecuteAsync(ForwardedContext(kind));
        string? scheme = TransferInfoFromReport.RequestSchemeOf(FtpUrl, result);

        Diagnostics.Assert("exit code and scheme", $"5|{expected}", $"{(int)result.ExitCode}|{scheme}");
        Assert.AreEqual(CurlExitCode.CouldntResolveProxy, result.ExitCode);
        Assert.AreEqual(expected, scheme);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ExecuteAsync_Forwarded_TheInfoAnswersHttpAndItsProtocolBit(bool hasReport)
    {
        TransferResult performed = TransferResult.Success(0) with { Report = hasReport ? new TransferReport() : null };
        RoutingFtpProtocolHandler handler = new(new FixedResultHandler(performed), new FixedResultHandler(TransferResult.Success(0)));

        TransferResult result = await handler.ExecuteAsync(ForwardedContext(ProxyKind.Http));
        TransferInfo info = TransferInfoFromReport.Of(result, FtpUrl, fileTimeRequested: false, TimeProvider.System);

        Diagnostics.Assert("scheme and protocol", "http|1", $"{info.Scheme}|{info.Protocol}");
        Assert.AreEqual("http", info.Scheme);
        Assert.AreEqual(CurlProtoHttp, info.Protocol);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ExecuteAsync_ForwardedThroughAnHttpsProxy_TheInfoAnswersHttpsAndItsProtocolBit(bool hasReport)
    {
        TransferResult performed = TransferResult.Success(0) with { Report = hasReport ? new TransferReport() : null };
        RoutingFtpProtocolHandler handler = new(new FixedResultHandler(performed), new FixedResultHandler(TransferResult.Success(0)));

        TransferResult result = await handler.ExecuteAsync(ForwardedContext(ProxyKind.Https));
        TransferInfo info = TransferInfoFromReport.Of(result, FtpUrl, fileTimeRequested: false, TimeProvider.System);

        Diagnostics.Assert("scheme and protocol", "https|2", $"{info.Scheme}|{info.Protocol}");
        Assert.AreEqual("https", info.Scheme);
        Assert.AreEqual(CurlProtoHttps, info.Protocol);
    }

    [TestMethod]
    public async Task ExecuteAsync_ForwardedThroughAnHttpsProxyWithTheHttpHandler_SendsCurlsRequestOverTls()
    {
        // The request real curl 8.22.0 sends a TLS proxy for
        // -x https://proxy -U pu:pp -u a:b ftp://example.test/dir/f.txt (measured, BL-6126), less
        // the User-Agent line the command-line tool adds and libcurl does not.
        const string ExpectedHead = "GET ftp://a:b@example.test/dir/f.txt HTTP/1.1\r\nHost: example.test:21\r\n"
            + "Proxy-Authorization: Basic cHU6cHA=\r\nAuthorization: Basic YTpi\r\n"
            + "Accept: */*\r\nProxy-Connection: Keep-Alive\r\n\r\n";
        ScriptedConnector proxy = new([Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 5\r\n\r\nhello")]);
        await using IEasyTransfer easy = new ManagedCurlEngine(
            TimeProvider.System,
            (_, _, cookies) => new ProtocolDispatcher(EngineComposition.CreateProtocolHandlers(
                proxy,
                new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "no datagrams"),
                new PassThroughTlsProvider(),
                new LoopbackDnsResolver(),
                cookies)),
            readEnvironmentVariable: _ => null).CreateEasy();
        easy.Options = new EasyOptions
        {
            Network = new EasyNetworkOptions { Url = "ftp://example.test/dir/f.txt" },
            Proxy = new EasyProxyOptions { Proxy = "https://proxy" },
            Authentication = new EasyAuthenticationOptions { UserPassword = "a:b", ProxyUserPassword = "pu:pp" },
        };

        CurlCode code = await easy.PerformAsync(CancellationToken.None);

        string sent = Encoding.ASCII.GetString(proxy.Written);
        Diagnostics.Act("code", code);
        Diagnostics.Act("sent", sent.ReplaceLineEndings("\n"));
        Diagnostics.Assert("scheme", "https", easy.Info.Scheme);
        Assert.AreEqual(CurlCode.Ok, code);
        ConnectTarget target = proxy.Targets.Single();
        Assert.AreEqual("proxy|443", $"{target.Host}|{target.Port}");
        Assert.IsTrue(target.UseTls);
        Assert.IsTrue(target.IsForwardProxy);
        Assert.AreEqual(ExpectedHead, sent);
        Assert.AreEqual("https", easy.Info.Scheme);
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

    private static TransferContext ForwardedContext(ProxyKind kind) => new()
    {
        Url = CurlUrl.Parse(FtpUrl),
        Output = new MemoryStream(),
        Http = new HttpRequestOptions { ForwardProxy = new ProxyEndpoint(kind, "nonexistent.invalid", 1, null) },
    };

    private sealed class FixedResultHandler(TransferResult result) : IProtocolHandler
    {
        public IReadOnlyCollection<string> SupportedSchemes => ["ftp"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context) => ValueTask.FromResult(result);
    }
}
