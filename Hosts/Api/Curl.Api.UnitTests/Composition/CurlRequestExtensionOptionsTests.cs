using Curl.Api.Codes;
using Curl.Api.Errors;
using Curl.Api.Options;
using Curl.Cli;
using Curl.Engine;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.Abstractions.Resolution;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.Composition;
using Curl.Extension.EncryptedDns;
using Curl.Extension.NamedPipe;
using Curl.Protocol.Abstractions;

namespace Curl.Api.Composition;

// CurlRequest.ExtensionOptions (BL-6724, ADR-1625): the real managed engine with an in-process test handler, so nothing
// is sent; the connection hook end to end uses a hook whose connector refuses, never a real pipe.
[TestClass]
public sealed class CurlRequestExtensionOptionsTests
{
    private const string ExtensionUrl = "example-extension://host/";
    private const string PipeName = @"\\.\pipe\curl-api-test";
    private static readonly string Sha256OfNothingHex = new('0', 64);

    [TestMethod]
    public async Task SendAsync_GraphQlChecksumAndSse_ActivateTheirRegisteredTransferHooks()
    {
        ReachedExtensionHandler handler = new();
        HashSet<string> activated = [];
        ExtensionHookActivation hooks = new(
            [.. ExtensionTransferHookCatalogue.Entries.Select(entry => RecordingWithoutRunning(entry, activated))],
            ExtensionConnectionHookCatalogue.Entries,
            ExtensionResolverHookCatalogue.Entries,
            ExtensionCertificateCheckHookCatalogue.Entries);
        await using CurlClient client = CurlClient.Create(new CurlClientOptions(), _ => null, _ => [handler], hooks);

        CurlResponse response = await client.SendAsync(
            new CurlRequest(HttpMethod.Post, ExtensionUrl)
            {
                ExtensionOptions = [new("graphql", "{ hello }"), new("--checksum", "sha256:" + Sha256OfNothingHex), new("sse", null)],
            },
            CancellationToken.None);
        await response.Body.DisposeAsync();

        CollectionAssert.IsSubsetOf(new[] { "GraphQlTransferHook", "ChecksumTransferHook", "ServerSentEventsTransferHook" }, activated.ToArray());
        Assert.AreEqual(1, handler.Transfers);
    }

    [TestMethod]
    public void HooksFor_GraphQl_PutsTheHandlerThroughTheGraphQlHook()
    {
        EngineExtensionHooks hooks = ExtensionHookActivation.Registered.HooksFor(Transfer(new Dictionary<string, string> { ["graphql"] = "{ hello }" }));

        ReachedExtensionHandler inner = new();
        IProtocolHandler wrapped = hooks.HandlerHooks!(inner);

        Assert.AreEqual("TransferHookingProtocolHandler", wrapped.GetType().Name);
        CollectionAssert.Contains(HooksOf(wrapped).Select(hook => hook.GetType().Name).ToArray(), "GraphQlTransferHook");
    }

    [TestMethod]
    public void HooksFor_NoExtensionOption_KeepsCurlsHandlerConnectorAndResolver()
    {
        EngineExtensionHooks hooks = ExtensionHookActivation.Registered.HooksFor(Transfer(new Dictionary<string, string>()));
        ReachedExtensionHandler handler = new();
        RefusingConnector connector = new();

        Assert.AreSame(handler, hooks.HandlerHooks!(handler));
        Assert.AreSame(connector, hooks.ConnectorOver!(connector, new UnusedTlsProvider()));
        Assert.AreSame(connector, hooks.CertificateCheckingConnectorOver!(connector));
    }

    [TestMethod]
    public void HooksFor_CertificateCheckOption_HandsTheChecksToTheResolverHook()
    {
        UnusedResolver resolver = new();
        CheckTakingResolverHook hook = new(resolver);
        ExtensionHookActivation activation = new(
            ExtensionTransferHookCatalogue.Entries,
            ExtensionConnectionHookCatalogue.Entries,
            [_ => hook],
            ExtensionCertificateCheckHookCatalogue.Entries);

        EngineExtensionHooks hooks = activation.HooksFor(Transfer(new Dictionary<string, string> { ["mldsa-verify"] = "" }));

        Assert.AreSame(resolver, hooks.ResolverOver!(new UnusedResolver()));
        Assert.AreEqual("mldsa-verify", hook.GivenChecks!.Hooks.Single().Option.Name);
    }

    // ADR-1703: what tells the engine that checks are active, and which.
    [TestMethod]
    public void HooksFor_CertificateCheckOptions_GivesTheEngineTheirNamesAndValues()
    {
        ExtensionHookActivation registered = ExtensionHookActivation.Registered;

        EngineExtensionHooks hooks = registered.HooksFor(Transfer(new Dictionary<string, string> { ["mldsa-verify"] = "", ["dane"] = "192.0.2.53" }));

        CollectionAssert.AreEquivalent(new[] { "--mldsa-verify", "", "--dane", "192.0.2.53" }, hooks.CertificateCheckOptions.ToArray());
        Assert.IsNotNull(hooks.ResolverRefusalNamingDatagramConnectorOver);
        Assert.IsEmpty(registered.HooksFor(Transfer(new Dictionary<string, string>())).CertificateCheckOptions);
    }

    // ADR-1828 (BL-7238): a check's own lookups go through the tunnel, or, for the DNS resolver's server, nowhere.
    [TestMethod]
    public async Task HooksFor_DaneBesideATunnel_LooksUpThroughTheTunnelAndNeverForTheResolversServer()
    {
        RefusingConnector tunnel = new();
        ExtensionHookActivation activation = new([], [_ => new ConnectorReplacingHook(tunnel)], [], ExtensionCertificateCheckHookCatalogue.Entries);
        EngineExtensionHooks hooks = activation.HooksFor(Transfer(new Dictionary<string, string> { ["dane"] = "192.0.2.53" }));
        RefusingConnector curlConnector = new();
        ConnectTarget server = new("example.test", 443, UseTls: true);

        hooks.LendTunnelToCertificateChecks!(curlConnector, new UnusedTlsProvider(), new UnusedDatagramConnector());
        ConnectResult resolversServer = await hooks.ResolverCertificateCheckingConnectorOver!(new ChainReportingConnector()).ConnectAsync(server, CancellationToken.None);
        int askedForTheResolversServer = tunnel.Attempts;
        ConnectResult transfersServer = await hooks.CertificateCheckingConnectorOver!(new ChainReportingConnector()).ConnectAsync(server, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, resolversServer.ExitCode);
        Assert.AreEqual(0, askedForTheResolversServer);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, transfersServer.ExitCode);
        Assert.IsGreaterThan(0, tunnel.Attempts);
        Assert.AreEqual(0, curlConnector.Attempts);
        Assert.AreEqual(CurlExitCode.FtpPortFailed, hooks.FtpListenerOver!(new UnusedListener()).RefusalBeforeListening!.ExitCode);
        CollectionAssert.AreEqual(new[] { "--dane", "192.0.2.53", hooks.ConnectionIdentity }, hooks.CertificateCheckOptions.ToArray());
    }

    // EXT-237 (ADR-1701): the handle's proxy reaches the resolver's own requests.
    [TestMethod]
    public void HooksFor_ProxyOption_LendsTheResolverHookTheProxyForEachUrl()
    {
        CheckTakingResolverHook hook = new(new UnusedResolver());
        ExtensionHookActivation activation = new([], [], [_ => hook], []);
        EasyOptions options = new() { Proxy = new() { Proxy = "socks5://127.0.0.1:1080", NoProxy = "exempt.example" } };

        _ = activation.HooksFor(new EngineExtensionTransfer(options, new RefusingConnector(), new UnusedListener())).ResolverOver!(new UnusedResolver());

        Assert.IsTrue(hook.GivenSelector!(new Uri("http://target.example/"), out ProxyEndpoint? proxy, out _));
        Assert.AreEqual((ProxyKind.Socks5, 1080), (proxy!.Kind, proxy.Port));
        Assert.IsTrue(hook.GivenSelector!(new Uri("http://exempt.example/"), out ProxyEndpoint? exempt, out _));
        Assert.IsNull(exempt);
    }

    // EXT-313 (ADR-2004): the handle's proxy reaches the lookups of a certificate check, also by the scheme of its own URL.
    [TestMethod]
    [DataRow(null, "socks5://127.0.0.1:1080", null, 1080)]
    [DataRow("https://target.example/", "socks5://127.0.0.1:1080", "192.0.2.53", null)]
    [DataRow("ftps://target.example/", null, null, 1090)]
    [DataRow("https://target.example/", null, null, null)]
    public void HooksFor_ProxyOptionOrVariable_LendsTheCertificateCheckTheProxyForTheServerItAsks(string? url, string? proxyOption, string? noProxy, int? expectedPort)
    {
        List<SelectorTakingCheck> checks = [];
        ExtensionHookActivation activation = new([], [], [], [_ =>
        {
            checks.Add(new());
            return checks[^1];
        }]);
        EasyOptions options = new() { Network = new() { Url = url }, Proxy = new() { Proxy = proxyOption, NoProxy = noProxy } };

        _ = activation.HooksFor(new EngineExtensionTransfer(options, new RefusingConnector(), new UnusedListener()) { ProxySelector = new(name => name == "ftps_proxy" ? "http://127.0.0.1:1090" : null) });

        Assert.HasCount(2, checks);
        foreach (SelectorTakingCheck check in checks)
        {
            Assert.IsTrue(check.GivenSelector!(new Uri("https://192.0.2.53:53/"), out ProxyEndpoint? proxy, out _));
            Assert.AreEqual(expectedPort, proxy?.Port);
        }
    }

    [TestMethod]
    public void HooksFor_Npipe_SelectsTheNamedPipeConnectionHook()
    {
        EngineExtensionHooks hooks = ExtensionHookActivation.Registered.HooksFor(Transfer(new Dictionary<string, string> { ["npipe"] = PipeName }));
        RefusingConnector curlConnector = new();

        IConnector connector = hooks.ConnectorOver!(curlConnector, new UnusedTlsProvider());

        Assert.AreNotSame(curlConnector, connector);
        Assert.StartsWith("Curl.Extension.NamedPipe", connector.GetType().Assembly.GetName().Name!);
    }

    [TestMethod]
    public async Task SendAsync_Npipe_RunsTheTransferOverTheConnectionHooksConnector()
    {
        RefusingConnector hookConnector = new();
        ExtensionHookActivation hooks = new(
            ExtensionTransferHookCatalogue.Entries,
            [values => values.ValueOf(NamedPipeExtension.Option) is null ? null : new ConnectorReplacingHook(hookConnector)],
            ExtensionResolverHookCatalogue.Entries,
            ExtensionCertificateCheckHookCatalogue.Entries);
        await using CurlClient client = CurlClient.Create(new CurlClientOptions(), _ => null, _ => [], hooks);

        CurlException failure = await Assert.ThrowsExactlyAsync<CurlException>(
            () => client.SendAsync(new CurlRequest(HttpMethod.Get, "http://127.0.0.1:1/") { ExtensionOptions = [new("npipe", PipeName)] }, CancellationToken.None));

        Assert.AreEqual(CurlCode.CouldntConnect, failure.Code);
        Assert.AreEqual(1, hookConnector.Attempts);
    }

    [TestMethod]
    public async Task SendAsync_UnknownName_FailsAsTheCommandLineRefusesIt()
    {
        CurlException failure = await RefusedAsync(Option("no-such-option", "x"));

        Assert.AreEqual(CurlCode.FailedInit, failure.Code);
        Assert.AreEqual("option --no-such-option: is unknown", failure.Message);
        Assert.AreEqual("curl: " + failure.Message, CommandLineParser.Parse(["--no-such-option", "x"]).Refusal!.StandardErrorLines[^2]);
    }

    [TestMethod]
    public async Task SendAsync_ValueOptionWithoutValue_FailsAsRequiringAParameter()
    {
        CurlException failure = await RefusedAsync(Option("--graphql", null));

        Assert.AreEqual(CurlCode.FailedInit, failure.Code);
        Assert.AreEqual("option --graphql: requires parameter", failure.Message);
        Assert.AreEqual("curl: " + failure.Message, CommandLineRefusal.RequiresParameter("--graphql").StandardErrorLines[^2]);
    }

    [TestMethod]
    public async Task SendAsync_TwoConnectionOptions_FailsAsTheCompositionRefusesThem()
    {
        CurlException failure = await RefusedAsync(Option("npipe", PipeName), Option("vm-socket", "3:1024"));

        Assert.AreEqual(CurlCode.FailedInit, failure.Code);
        Assert.AreEqual("the options --npipe and --vm-socket each supply the connection a transfer runs over; give only one of them", failure.Message);
    }

    [TestMethod]
    public async Task SendAsync_ConnectionOptionBesideUnixSocket_FailsAsTheCompositionRefusesThem()
    {
        CurlException failure = await RefusedOverNetworkAsync(new CurlNetworkOptions { UnixSocketPath = "/run/test.sock" }, new KeyValuePair<string, string?>("npipe", PipeName));

        Assert.AreEqual(CurlCode.FailedInit, failure.Code);
        Assert.AreEqual("the options --npipe and --unix-socket each supply the connection a transfer runs over; give only one of them", failure.Message);
    }

    [TestMethod]
    public async Task SendAsync_ConnectionOptionBesideAbstractUnixSocket_FailsAsTheCompositionRefusesThem()
    {
        CurlException failure = await RefusedOverNetworkAsync(new CurlNetworkOptions { AbstractUnixSocket = "test" }, new KeyValuePair<string, string?>("npipe", PipeName));

        Assert.AreEqual("the options --npipe and --abstract-unix-socket each supply the connection a transfer runs over; give only one of them", failure.Message);
    }

    [TestMethod]
    public async Task SendAsync_ValueAnExtensionRefuses_FailsWithItsMessageWithoutTheParameterName()
    {
        CurlException failure = await RefusedAsync(Option("npipe", "not-a-pipe"));

        Assert.AreEqual(CurlCode.FailedInit, failure.Code);
        Assert.AreEqual(@"--npipe needs a named pipe such as \\.\pipe\name, not 'not-a-pipe'", failure.Message);
    }

    [TestMethod]
    public async Task SendAsync_AnArgumentNullExceptionFromAnActivator_IsNotReportedAsAnOptionError()
    {
        ExtensionHookActivation hooks = new([_ => throw new ArgumentNullException("values")], [], [], []);
        await using CurlClient client = CurlClient.Create(new CurlClientOptions(), _ => null, _ => [], hooks);

        _ = await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            () => client.SendAsync(new CurlRequest(HttpMethod.Get, ExtensionUrl) { ExtensionOptions = [new("sse", null)] }, CancellationToken.None));
    }

    [TestMethod]
    public async Task SendAsync_OptionAnArgumentExpanderRewritesTheCommandLineFor_IsRefused()
    {
        CurlException failure = await RefusedAsync(Option("http-file", "requests.http"));

        Assert.AreEqual(CurlCode.FailedInit, failure.Code);
        Assert.AreEqual("option --http-file: rewrites the command line and cannot be set on a request", failure.Message);
    }

    [TestMethod]
    public async Task SendAsync_CurlExtensionsZero_RefusesEveryExtensionOptionAsUnknown()
    {
        ReachedExtensionHandler handler = new();
        await using CurlClient client = CurlClient.Create(new CurlClientOptions(), name => name == "CURL_EXTENSIONS" ? "0" : null, _ => [handler], ExtensionHookActivation.Registered);

        CurlException failure = await Assert.ThrowsExactlyAsync<CurlException>(
            () => client.SendAsync(new CurlRequest(HttpMethod.Get, ExtensionUrl) { ExtensionOptions = [new("sse", null)] }, CancellationToken.None));

        Assert.AreEqual(CurlCode.FailedInit, failure.Code);
        Assert.AreEqual("option --sse: is unknown", failure.Message);
        Assert.AreEqual(0, handler.Transfers);
    }

    [TestMethod]
    public async Task SendAsync_ClientOverAGivenEngine_RefusesEveryExtensionOptionAsUnknown()
    {
        await using CurlClient client = new(new ManagedCurlEngine(null));

        CurlException failure = await Assert.ThrowsExactlyAsync<CurlException>(
            () => client.SendAsync(new CurlRequest(HttpMethod.Get, ExtensionUrl) { ExtensionOptions = [new("sse", null)] }, CancellationToken.None));

        Assert.AreEqual("option --sse: is unknown", failure.Message);
    }

    [TestMethod]
    public async Task SendAsync_ExtensionOptionsBesideDns_SetsBothTheLaterWinning()
    {
        IReadOnlyDictionary<string, string>? seen = null;
        ExtensionHookActivation hooks = new([values => Recording(values, value => seen = value)], [], [], []);
        await using CurlClient client = CurlClient.Create(new CurlClientOptions(), _ => null, _ => [new ReachedExtensionHandler()], hooks);

        CurlResponse response = await client.SendAsync(
            new CurlRequest(HttpMethod.Get, ExtensionUrl)
            {
                Dns = new CurlDnsOptions { Transport = "udp", Json = true },
                ExtensionOptions = [new("dns-transport", "tcp")],
            },
            CancellationToken.None);
        await response.Body.DisposeAsync();

        Assert.IsNotNull(seen);
        Assert.AreEqual("tcp", seen["dns-transport"]);
        Assert.AreEqual(string.Empty, seen["dns-json"]);
    }

    [TestMethod]
    public void ValuesOf_FlagWithAValueAndAnOptionGivenTwice_KeepsTheFlagEmptyAndTheLastValue()
    {
        RequestExtensionOptionReader reader = RequestExtensionOptionReader.For(_ => null);

        Dictionary<string, string> values = reader.ValuesOf([new("sse", "ignored"), new("checksum", "sha1:a"), new("--checksum", "sha1:b")]);

        Assert.AreEqual(string.Empty, values["sse"]);
        Assert.AreEqual("sha1:b", values["checksum"]);
    }

    [TestMethod]
    public void ExpanderOptionNames_TrailingExpander_NamesItsOptionAndItsCompanions()
    {
        string[] names = [.. RequestExtensionOptionReader.ExpanderOptionNames(ExtensionArgumentExpanderCatalogue.Entries)];

        CollectionAssert.Contains(names, "http-file");
        Assert.IsGreaterThan(ExtensionArgumentExpanderCatalogue.Entries.Count, names.Length);
    }

    [TestMethod]
    public void ExpanderOptionNames_PlainExpander_NamesItsOptionAlone()
    {
        string[] names = [.. RequestExtensionOptionReader.ExpanderOptionNames([new PlainExpander()])];

        CollectionAssert.AreEqual(new[] { "plain-expanded" }, names);
    }

    [TestMethod]
    public void ValuesOf_TlsTrustOfTheTransfer_ReachesTheHooksValues()
    {
        EasyOptions options = new()
        {
            Tls = new() { Origin = new() { VerifyPeer = false, CertificateAuthorityFile = "ca.pem", SslOptions = Curl.Api.Options.Tls.SslOptions.NoRevoke }, Proxy = new() { PinnedPublicKey = "sha256//x" } },
        };

        ExtensionOptionValues values = ExtensionHookActivation.ValuesOf(options);

        Assert.IsTrue(values.TlsTrust.Insecure);
        Assert.AreEqual("ca.pem", values.TlsTrust.CaCertificateFile);
        Assert.IsTrue(values.TlsTrust.SkipRevocationCheck);
        Assert.IsFalse(values.TlsTrust.ProxyInsecure);
        Assert.AreEqual("sha256//x", values.TlsTrust.ProxyPinnedPublicKey);
        Assert.IsFalse(values.TlsTrust.RevocationCheckBestEffort);
    }

    [TestMethod]
    public void ValuesOf_TheRevocationSettingsOfTheTransfer_ReachTheHooksValues()
    {
        EasyOptions options = new()
        {
            Tls = new()
            {
                VerifyStatus = true,
                Origin = new() { RevocationListFile = "o.crl", SslOptions = Curl.Api.Options.Tls.SslOptions.RevokeBestEffort },
                Proxy = new() { RevocationListFile = "p.crl" },
            },
        };

        Assert.AreEqual(
            new ExtensionTlsTrust(RevocationCheckBestEffort: true, RequiresCertificateStatus: true, CertificateRevocationListFile: "o.crl", ProxyCertificateRevocationListFile: "p.crl"),
            ExtensionHookActivation.ValuesOf(options).TlsTrust);
    }

    [TestMethod]
    public void ExtensionOptions_Null_IsRefused()
    {
        _ = Assert.ThrowsExactly<ArgumentNullException>(() => new CurlRequest(HttpMethod.Get, ExtensionUrl) { ExtensionOptions = null! });
    }

    private static KeyValuePair<string, string?> Option(string name, string? value) => new(name, value);

    private static Task<CurlException> RefusedAsync(params KeyValuePair<string, string?>[] options) =>
        RefusedOverNetworkAsync(null, options);

    private static async Task<CurlException> RefusedOverNetworkAsync(CurlNetworkOptions? network, params KeyValuePair<string, string?>[] options)
    {
        ReachedExtensionHandler handler = new();
        await using CurlClient client = CurlClient.Create(new CurlClientOptions(), _ => null, _ => [handler], ExtensionHookActivation.Registered);

        CurlException failure = await Assert.ThrowsExactlyAsync<CurlException>(
            () => client.SendAsync(new CurlRequest(HttpMethod.Get, ExtensionUrl) { ExtensionOptions = options, Network = network }, CancellationToken.None));

        Assert.AreEqual(0, handler.Transfers);
        return failure;
    }

    private static Func<ExtensionOptionValues, ITransferHook?> RecordingWithoutRunning(Func<ExtensionOptionValues, ITransferHook?> activator, HashSet<string> activated) =>
        values =>
        {
            if (activator(values) is { } hook)
            {
                activated.Add(hook.GetType().Name);
            }

            return null;
        };

    private static ITransferHook? Recording(ExtensionOptionValues values, Action<IReadOnlyDictionary<string, string>> record)
    {
        record(new Dictionary<string, string>
        {
            ["dns-transport"] = values.ValueOf(new ExtensionOption("dns-transport", ExtensionOptionArgument.Value, string.Empty))!,
            ["dns-json"] = values.ValueOf(new ExtensionOption("dns-json", ExtensionOptionArgument.None, string.Empty))!,
        });
        return null;
    }

    private static EngineExtensionTransfer Transfer(Dictionary<string, string> values) =>
        new(new EasyOptions { ExtensionOptions = values }, new RefusingConnector(), new UnusedListener());

    private static IReadOnlyList<ITransferHook> HooksOf(IProtocolHandler wrapped) =>
        (IReadOnlyList<ITransferHook>)wrapped.GetType()
            .GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Single(field => field.FieldType == typeof(IReadOnlyList<ITransferHook>))
            .GetValue(wrapped)!;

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

    /// <summary>A connector that counts each connection asked of it and refuses every one, so nothing is sent.</summary>
    private sealed class RefusingConnector : IConnector
    {
        public int Attempts { get; private set; }

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Attempts++;
            return ValueTask.FromResult(ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused by the test"));
        }
    }

    private sealed class SelectorTakingCheck : ICertificateCheckHook
    {
        public ExtensionOption Option { get; } = new("test-check", ExtensionOptionArgument.None, "Test check");

        public EndpointProxySelector? GivenSelector { get; private set; }

        public void LookUpThroughProxyOf(EndpointProxySelector selectProxy) => GivenSelector = selectProxy;

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken) =>
            throw new AssertFailedException("Nothing is checked.");
    }

    private sealed class ConnectorReplacingHook(IConnector connector) : IConnectionHook
    {
        public ExtensionOption Option => NamedPipeExtension.Option;

        public IConnector ConnectorOver(IConnector curlConnector) => connector;
    }

    private sealed class CheckTakingResolverHook(IDnsResolver resolver) : IResolverHook
    {
        public ExtensionOption Option => EncryptedDnsExtension.DnsOverQuicOption;

        public CertificateCheckHooks? GivenChecks { get; private set; }

        public EndpointProxySelector? GivenSelector { get; private set; }

        public IDnsResolver ResolverOver(IDnsResolver curlResolver) => throw new AssertFailedException("the checks were dropped");

        public IDnsResolver ResolverOver(IDnsResolver curlResolver, ResolverHookServices services)
        {
            GivenChecks = services.CertificateChecks;
            GivenSelector = services.SelectProxy;
            return resolver;
        }
    }

    private sealed class UnusedResolver : IDnsResolver
    {
        public ValueTask<IReadOnlyList<System.Net.IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class PlainExpander : Curl.Extension.Abstractions.Arguments.IArgumentExpander
    {
        public ExtensionOption Option { get; } = new("plain-expanded", ExtensionOptionArgument.Value, string.Empty);

        public IReadOnlyList<string> ArgumentsFor(string value, Curl.Extension.Abstractions.Arguments.ArgumentExpansionContext context) => [];
    }

    private sealed class UnusedListener : IConnectionListener
    {
        public ValueTask<ListenResult> ListenAsync(ListenTarget target, CancellationToken cancellationToken) =>
            throw new AssertFailedException("The test's listener is never asked.");
    }

    private sealed class UnusedDatagramConnector : IDatagramConnector
    {
        public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken) =>
            throw new AssertFailedException("The test's datagram connector is never asked.");
    }

    /// <summary>Reports a chain curl accepted for every connection.</summary>
    private sealed class ChainReportingConnector : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            ValueTask.FromResult(ConnectResult.Connected(new UnusedConnection(), null, peerCertificates: [new byte[] { 0x30, 0x01 }]));
    }

    private sealed class UnusedConnection : IConnection
    {
        public bool IsSecure => true;

        public System.Net.EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => ValueTask.FromResult(0);

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class UnusedTlsProvider : ITlsProvider
    {
        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
            throw new AssertFailedException("The test's TLS provider is never asked.");
    }
}
