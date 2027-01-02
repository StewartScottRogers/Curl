using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.Options;
using Curl.Api.Options.Network;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins <see cref="ManagedCurlEngine" />'s public constructor that takes a host's extension handlers (ADR-0999,
/// BL-4098): a transfer to an extension's scheme reaches its handler, and with none that scheme is unsupported.
/// </summary>
[TestClass]
public sealed class ManagedCurlEngineExtensionTests
{
    private const string ExtensionUrl = "example-extension://host/";

    [TestMethod]
    public async Task PerformAsync_WithAnExtensionHandler_ReachesItForItsScheme()
    {
        ReachedExtensionHandler handler = new();
        await using ManagedCurlEngine engine = new(_ => [handler]);
        await using IEasyTransfer easy = engine.CreateEasy();
        easy.Options = new EasyOptions { Network = new EasyNetworkOptions { Url = ExtensionUrl } };

        CurlCode code = await easy.PerformAsync(CancellationToken.None);

        Assert.AreEqual(CurlCode.Ok, code);
        Assert.AreEqual(1, handler.Transfers);
    }

    [TestMethod]
    public async Task PerformAsync_WithNoExtensionHandlers_RefusesTheExtensionScheme()
    {
        await using ManagedCurlEngine engine = new(null);
        await using IEasyTransfer easy = engine.CreateEasy();
        easy.Options = new EasyOptions { Network = new EasyNetworkOptions { Url = ExtensionUrl } };

        CurlCode code = await easy.PerformAsync(CancellationToken.None);

        Assert.AreEqual(CurlCode.UnsupportedProtocol, code);
    }

    [TestMethod]
    public async Task PerformAsync_WithTransferHooks_GivesThemTheTransfersExtensionOptionsAndRunsWhatTheyWrap()
    {
        ReachedExtensionHandler handler = new();
        IReadOnlyDictionary<string, string>? seen = null;
        int wrapped = 0;
        await using ManagedCurlEngine engine = new(
            _ => [handler],
            transfer =>
            {
                seen = transfer.Options.ExtensionOptions;
                return new EngineExtensionHooks
                {
                    HandlerHooks = inner =>
                    {
                        wrapped++;
                        return inner;
                    },
                };
            });
        await using IEasyTransfer easy = engine.CreateEasy();
        easy.Options = new EasyOptions
        {
            Network = new EasyNetworkOptions { Url = ExtensionUrl },
            ExtensionOptions = new Dictionary<string, string> { ["dns-json"] = string.Empty },
        };

        CurlCode code = await easy.PerformAsync(CancellationToken.None);

        Assert.AreEqual(CurlCode.Ok, code);
        Assert.IsNotNull(seen);
        Assert.IsTrue(seen.ContainsKey("dns-json"));
        Assert.IsGreaterThan(0, wrapped);
        Assert.AreEqual(1, handler.Transfers);
    }

    [TestMethod]
    public async Task PerformAsync_WithADiagnosticLog_GivesItToTheHandlersTransferContext()
    {
        RecordingLog log = new();
        LogWritingExtensionHandler handler = new();
        await using ManagedCurlEngine engine = new(_ => [handler], null, log);
        await using IEasyTransfer easy = engine.CreateEasy();
        easy.Options = new EasyOptions { Network = new EasyNetworkOptions { Url = ExtensionUrl } };

        CurlCode code = await easy.PerformAsync(CancellationToken.None);

        Assert.AreEqual(CurlCode.Ok, code);
        CollectionAssert.Contains(log.Lines, "extension: written by the handler");
        Assert.AreSame(log, engine.Shared.DiagnosticLog);
        Assert.AreSame(log, engine.Shared.WithOwnCaches().DiagnosticLog);
    }

    [TestMethod]
    public async Task PerformAsync_WithoutADiagnosticLog_GivesTheHandlerNoLog()
    {
        LogWritingExtensionHandler handler = new();
        await using ManagedCurlEngine engine = new(_ => [handler]);
        await using IEasyTransfer easy = engine.CreateEasy();
        easy.Options = new EasyOptions { Network = new EasyNetworkOptions { Url = ExtensionUrl } };

        _ = await easy.PerformAsync(CancellationToken.None);

        Assert.IsFalse(handler.LogWasEnabled);
        Assert.IsNull(engine.Shared.DiagnosticLog);
    }

    private sealed class RecordingLog : IDiagnosticLog
    {
        public List<string> Lines { get; } = [];

        public bool IsEnabled(DiagnosticLogLevel level) => true;

        public void Write(DiagnosticLogLevel level, string component, string message) => Lines.Add(component + ": " + message);
    }

    private sealed class LogWritingExtensionHandler : IProtocolHandler
    {
        public bool LogWasEnabled { get; private set; }

        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["example-extension"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            LogWasEnabled = context.DiagnosticLog.IsEnabled(DiagnosticLogLevel.Error);
            context.DiagnosticLog.Write(DiagnosticLogLevel.Info, "extension", "written by the handler");
            return ValueTask.FromResult(TransferResult.Success(0));
        }
    }

    [TestMethod]
    public async Task PerformAsync_WithTransferHooksThatActivateNone_RunsTheHandlerUnwrapped()
    {
        ReachedExtensionHandler handler = new();
        await using ManagedCurlEngine engine = new(_ => [handler], _ => EngineExtensionHooks.None);
        await using IEasyTransfer easy = engine.CreateEasy();
        easy.Options = new EasyOptions { Network = new EasyNetworkOptions { Url = ExtensionUrl } };

        CurlCode code = await easy.PerformAsync(CancellationToken.None);

        Assert.AreEqual(CurlCode.Ok, code);
        Assert.AreEqual(1, handler.Transfers);
    }

    [TestMethod]
    public async Task PerformAsync_WithExtensionHooks_AsksWithTheTransfersOptionsAndPutsEveryHookInPlace()
    {
        ProtocolHandlerServices? services = null;
        ReachedExtensionHandler handler = new();
        EngineExtensionTransfer? asked = null;
        ITlsProvider? tlsGivenToConnectionHook = null;
        int handlerHooks = 0, connectors = 0, datagramConnectors = 0, certificateConnectors = 0;
        IDnsResolver hookResolver = new UnusedResolver();
        ITlsProvider hookTlsProvider = new UnusedTlsProvider();
        await using ManagedCurlEngine engine = new(
            given =>
            {
                services = given;
                return [handler];
            },
            transfer =>
            {
                asked = transfer;
                return new EngineExtensionHooks
                {
                    HandlerHooks = inner =>
                    {
                        handlerHooks++;
                        return inner;
                    },
                    ConnectorOver = (curlConnector, tlsProvider) =>
                    {
                        connectors++;
                        tlsGivenToConnectionHook = tlsProvider;
                        return curlConnector;
                    },
                    DatagramConnectorOver = curlDatagramConnector =>
                    {
                        datagramConnectors++;
                        return curlDatagramConnector;
                    },
                    ResolverOver = _ => hookResolver,
                    CertificateCheckingConnectorOver = connector =>
                    {
                        certificateConnectors++;
                        return connector;
                    },
                    CertificateCheckingTlsProviderOver = _ => hookTlsProvider,
                };
            });
        await using IEasyTransfer easy = engine.CreateEasy();
        easy.Options = new EasyOptions
        {
            Network = new EasyNetworkOptions { Url = ExtensionUrl },
            ExtensionOptions = new Dictionary<string, string> { ["npipe"] = "pipe" },
        };

        CurlCode code = await easy.PerformAsync(CancellationToken.None);

        Assert.AreEqual(CurlCode.Ok, code);
        Assert.IsNotNull(asked);
        Assert.AreEqual("pipe", asked.Options.ExtensionOptions["npipe"]);
        Assert.IsNotNull(asked.Connector);
        Assert.IsNotNull(asked.Listener);
        Assert.IsGreaterThan(0, handlerHooks);
        Assert.AreEqual(1, connectors);
        Assert.IsNotNull(tlsGivenToConnectionHook);
        Assert.AreEqual(2, datagramConnectors, "once for the QUIC dialer's transports, once for the handlers (BL-6726)");
        Assert.AreEqual(3, certificateConnectors, "once for the hooks' own connects, once for the hooks that carry the transfer (ADR-2064), once for the handlers (ADR-1682)");
        Assert.IsNotNull(services);
        Assert.AreSame(hookResolver, services.DnsResolver);
        Assert.AreSame(hookTlsProvider, services.TlsProvider);
        Assert.AreEqual(1, handler.Transfers);
    }

    [TestMethod]
    public async Task PerformAsync_WithExtensionHooksThatActivateNone_RunsTheHandlerOnCurlsOwnPieces()
    {
        ReachedExtensionHandler handler = new();
        await using ManagedCurlEngine engine = new(_ => [handler], null);
        await using IEasyTransfer easy = engine.CreateEasy();
        easy.Options = new EasyOptions { Network = new EasyNetworkOptions { Url = ExtensionUrl } };

        CurlCode code = await easy.PerformAsync(CancellationToken.None);

        Assert.AreEqual(CurlCode.Ok, code);
        Assert.AreEqual(1, handler.Transfers);
    }

    private sealed class UnusedResolver : IDnsResolver
    {
        public ValueTask<IReadOnlyList<System.Net.IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) =>
            throw new AssertFailedException("The test's resolver is never asked.");
    }

    private sealed class UnusedTlsProvider : ITlsProvider
    {
        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
            throw new AssertFailedException("The test's TLS provider is never asked.");
    }

    private sealed class ReachedExtensionHandler : IProtocolHandler
    {
        public int Transfers { get; private set; }

        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["example-extension"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            Transfers++;
            return ValueTask.FromResult(TransferResult.Success(0));
        }
    }
}
