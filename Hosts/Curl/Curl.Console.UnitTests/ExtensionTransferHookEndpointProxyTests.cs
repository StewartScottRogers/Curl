using System.Text;
using Curl.Core;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// EXT-220 (ADR-1662): the Console lends the transfer hooks a choice of proxy for their own endpoints made by each
/// endpoint's URL, so an <c>https</c> token endpoint reads <c>HTTPS_PROXY</c> and an <c>http</c> collector
/// <c>http_proxy</c> whatever the transfer's URL is, and <c>-x</c> still wins for both.
/// </summary>
[TestClass]
public sealed class ExtensionTransferHookEndpointProxyTests
{
    private const string Response = "HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok";
    private static readonly ExtensionOption HookOption = new("test-hook", ExtensionOptionArgument.Value, "Test hook");

    private readonly MemoryStream standardError = new();
    private readonly ScriptedConnector server = new([Encoding.Latin1.GetBytes(Response)]);
    private readonly ServicesRecordingHook hook = new();

    [TestMethod]
    public async Task RunAsync_HttpsProxyOnlyAndAnHttpTransfer_LendsTheHooksHttpsProxyForAnHttpsEndpointAndNoneForAnHttpOne()
    {
        int exitCode = await RunAsync(new ProxySelector(Variables(("HTTPS_PROXY", "http://127.0.0.1:27012"))), "-sS", "--test-hook", "on", "http://127.0.0.1:20601/");

        Assert.AreEqual(0, exitCode, Encoding.UTF8.GetString(standardError.ToArray()));
        Assert.AreEqual(27012, ProxyFor("https://127.0.0.1:27011/token")!.Port);
        Assert.IsNull(ProxyFor("http://otel.example:27096/v1/traces"));
    }

    [TestMethod]
    public async Task RunAsync_HttpProxyOnlyAndAnHttpTransfer_LendsTheHooksNoProxyForAnHttpsEndpoint()
    {
        int exitCode = await RunAsync(new ProxySelector(Variables(("http_proxy", "http://127.0.0.1:27013"))), "-sS", "--noproxy", "127.0.0.1", "--test-hook", "on", "http://127.0.0.1:20601/");

        Assert.AreEqual(0, exitCode, Encoding.UTF8.GetString(standardError.ToArray()));
        Assert.IsNull(ProxyFor("https://tok.example/token"));
        Assert.AreEqual(27013, ProxyFor("http://otel.example:27096/v1/traces")!.Port);
        Assert.IsNull(ProxyFor("http://127.0.0.1:27096/v1/traces"));
    }

    [TestMethod]
    public async Task RunAsync_ProxyOptionGiven_LendsTheHooksItForEveryEndpointWithTheProxyUser()
    {
        int exitCode = await RunAsync(new ProxySelector(Variables(("HTTPS_PROXY", "http://127.0.0.1:27012"))), "-sS", "-x", "http://127.0.0.1:27014", "-U", "u:p", "--test-hook", "on", "http://127.0.0.1:20601/");

        Assert.AreEqual(0, exitCode, Encoding.UTF8.GetString(standardError.ToArray()));
        Assert.AreEqual(27014, ProxyFor("https://tok.example/token")!.Port);
        Assert.AreEqual("u", ProxyFor("http://otel.example:27096/v1/traces")!.Credential!.UserName);
    }

    [TestMethod]
    public async Task RunAsync_NoProxySelectorGiven_LendsTheHooksNone()
    {
        int exitCode = await RunAsync(null, "-sS", "--test-hook", "on", "http://127.0.0.1:20601/");

        Assert.AreEqual(0, exitCode, Encoding.UTF8.GetString(standardError.ToArray()));
        Assert.IsNull(hook.Services!.EndpointProxySelector);
    }

    private ProxyEndpoint? ProxyFor(string endpoint)
    {
        Assert.IsTrue(hook.Services!.EndpointProxySelector!(new Uri(endpoint), out ProxyEndpoint? proxy, out TransferResult? failure), failure?.ErrorMessage);
        return proxy;
    }

    private static Func<string, string?> Variables(params (string Name, string Value)[] variables) =>
        name => variables.FirstOrDefault(variable => variable.Name == name).Value;

    private Task<int> RunAsync(ProxySelector? proxySelector, params string[] arguments) =>
        CurlComposition.CreateRunner(
                new MemoryStream(),
                standardError,
                new MemoryStream(),
                server,
                new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"),
                extensionOptions: [HookOption],
                extensionTransferHookActivators: [values => values.ValueOf(HookOption) is null ? null : hook],
                proxySelector: proxySelector)
            .RunAsync(arguments);

    private sealed class ServicesRecordingHook : ITransferHook
    {
        public TransferHookServices? Services { get; private set; }

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context, TransferHookServices services, Func<ITransferContext, ValueTask<TransferResult>> next)
        {
            Services = services;
            return next(context);
        }
    }
}
