using Curl.Api.Options;
using Curl.Api.Options.Proxy;
using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// EXT-220 (ADR-1662): <see cref="EngineExtensionTransfer.TrySelectEndpointProxy" /> chooses the proxy for a hook's own
/// endpoint by that endpoint's URL, as the engine chooses one for a URL a handle fetches: the handle's proxy when set, else
/// the variable of the endpoint's own scheme, with the no-proxy list matched against the endpoint's host.
/// </summary>
[TestClass]
public sealed class EngineExtensionTransferTests
{
    private const string TokenEndpoint = "https://127.0.0.1:27011/token";

    [TestMethod]
    public void TrySelectEndpointProxy_AnHttpsEndpointWithHttpsProxySet_ChoosesItAndAnHttpEndpointGoesDirect()
    {
        EngineExtensionTransfer transfer = TransferWith(new EasyOptions(), ("HTTPS_PROXY", "http://127.0.0.1:27012"));

        Assert.IsTrue(transfer.TrySelectEndpointProxy(new Uri(TokenEndpoint), out ProxyEndpoint? https, out _));
        Assert.IsTrue(transfer.TrySelectEndpointProxy(new Uri("http://otel.example:27096/v1/traces"), out ProxyEndpoint? http, out _));

        Assert.AreEqual(27012, https!.Port);
        Assert.IsNull(http);
    }

    [TestMethod]
    public void TrySelectEndpointProxy_AnHttpEndpointWithHttpProxySet_ChoosesIt()
    {
        EngineExtensionTransfer transfer = TransferWith(new EasyOptions(), ("http_proxy", "http://127.0.0.1:27013"));

        Assert.IsTrue(transfer.TrySelectEndpointProxy(new Uri("http://otel.example:27096/v1/traces"), out ProxyEndpoint? proxy, out _));

        Assert.AreEqual(27013, proxy!.Port);
    }

    [TestMethod]
    public void TrySelectEndpointProxy_TheHandlesProxyAndUser_WinOverTheVariables()
    {
        EasyOptions options = new()
        {
            Proxy = new EasyProxyOptions { Proxy = "http://127.0.0.1:27014" },
            Authentication = new Curl.Api.Options.Authentication.EasyAuthenticationOptions { ProxyUserPassword = "u%41:p" },
        };
        EngineExtensionTransfer transfer = TransferWith(options, ("HTTPS_PROXY", "http://127.0.0.1:27012"));

        Assert.IsTrue(transfer.TrySelectEndpointProxy(new Uri(TokenEndpoint), out ProxyEndpoint? proxy, out _));

        Assert.AreEqual(27014, proxy!.Port);
        Assert.AreEqual("u%41", proxy.Credential!.UserName);
    }

    [TestMethod]
    public void TrySelectEndpointProxy_ANoProxyVariableNamingTheEndpointsHost_GoesDirect()
    {
        EngineExtensionTransfer transfer = TransferWith(new EasyOptions(), ("HTTPS_PROXY", "http://127.0.0.1:27012"), ("NO_PROXY", "127.0.0.1"));

        Assert.IsTrue(transfer.TrySelectEndpointProxy(new Uri(TokenEndpoint), out ProxyEndpoint? proxy, out _));

        Assert.IsNull(proxy);
    }

    [TestMethod]
    public void TrySelectEndpointProxy_AnUnusableVariableForTheEndpointsScheme_FailsWithTheSelectorsExitCode()
    {
        EngineExtensionTransfer transfer = TransferWith(new EasyOptions(), ("HTTPS_PROXY", "foo://127.0.0.1:27012"));

        Assert.IsFalse(transfer.TrySelectEndpointProxy(new Uri(TokenEndpoint), out _, out TransferResult? failure));

        // curl fails a proxy text of a scheme it does not know with exit 7 (ProxyUrlParser).
        Assert.AreEqual(CurlExitCode.CouldntConnect, failure.ExitCode);
    }

    [TestMethod]
    public void TrySelectEndpointProxy_TheDefaultSelector_ReadsNoVariable()
    {
        EngineExtensionTransfer transfer = new(new EasyOptions(), null!, null!);

        Assert.IsTrue(transfer.TrySelectEndpointProxy(new Uri(TokenEndpoint), out ProxyEndpoint? proxy, out _));

        Assert.IsNull(proxy);
    }

    [TestMethod]
    public void TrySelectEndpointProxy_NoEndpoint_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => new EngineExtensionTransfer(new EasyOptions(), null!, null!).TrySelectEndpointProxy(null!, out _, out _));

    private static EngineExtensionTransfer TransferWith(EasyOptions options, params (string Name, string Value)[] variables) =>
        new(options, null!, null!)
        {
            ProxySelector = new ProxySelector(name => variables.FirstOrDefault(variable => variable.Name == name).Value),
        };
}
