using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Curl.Cli;
using Curl.Engine;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that the Console passes the connection hook an option group's extension options activate down to the
/// engine (ADR-1010): a transfer with the option given runs over the hook's connector, two such options are a
/// command-line error with exit 2, and a transfer without one keeps curl's connector.
/// </summary>
[TestClass]
public sealed class ExtensionConnectionHookTests
{
    private static readonly ITlsProvider CurlTls = new UnusedTlsProvider();

    private static readonly ExtensionOption PipeOption = new("test-pipe", ExtensionOptionArgument.Value, "Test pipe");
    private static readonly ExtensionOption TunnelOption = new("test-tunnel", ExtensionOptionArgument.None, "Test tunnel");

    private readonly MemoryStream standardOutput = new();
    private readonly MemoryStream standardError = new();
    private readonly ScriptedConnector curlServer = new([Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 4\r\n\r\ncurl")]);
    private readonly ScriptedConnector hookServer = new([Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 4\r\n\r\nhook")]);
    private readonly RecordingDatagramConnector curlDatagrams = new(CurlExitCode.CouldntConnect, "unused");

    private string StandardErrorText => Encoding.UTF8.GetString(standardError.ToArray());

    [TestMethod]
    public async Task RunAsync_ExtensionOptionGiven_TransfersOverTheExtensionsConnector()
    {
        int exitCode = await RunAsync("-sS", "--test-pipe", "p1", "http://127.0.0.1:20602/");

        Assert.AreEqual(0, exitCode, StandardErrorText);
        Assert.AreEqual("hook", Encoding.UTF8.GetString(standardOutput.ToArray()));
        Assert.Contains("GET / HTTP/1.1\r\n", Encoding.Latin1.GetString(hookServer.Written));
        Assert.IsEmpty(curlServer.Written);
    }

    [TestMethod]
    public async Task RunAsync_TwoConnectionHookOptionsGiven_ExitsTwoNamingBothOptions()
    {
        int exitCode = await RunAsync("-sS", "--test-pipe", "p1", "--test-tunnel", "http://127.0.0.1:20602/");

        Assert.AreEqual(2, exitCode);
        Assert.AreEqual(
            "curl: the options --test-pipe and --test-tunnel each supply the connection a transfer runs over; give only one of them\n"
                + "curl: try 'curl --help' or 'curl --manual' for more information\n",
            StandardErrorText.ReplaceLineEndings("\n"));
        Assert.AreEqual(0, standardOutput.Length);
        Assert.IsEmpty(curlServer.Written);
        Assert.IsEmpty(hookServer.Written);
    }

    [TestMethod]
    [DataRow("--unix-socket")]
    [DataRow("--abstract-unix-socket")]
    public async Task RunAsync_ConnectionHookOptionWithCurlSocketOption_ExitsTwoNamingBothOptions(string curlSocketOption)
    {
        int exitCode = await RunAsync("-sS", "--test-pipe", "p1", curlSocketOption, "/tmp/nosuch.sock", "http://127.0.0.1:20602/");

        Assert.AreEqual(2, exitCode);
        Assert.AreEqual(
            $"curl: the options --test-pipe and {curlSocketOption} each supply the connection a transfer runs over; give only one of them\n"
                + "curl: try 'curl --help' or 'curl --manual' for more information\n",
            StandardErrorText.ReplaceLineEndings("\n"));
        Assert.AreEqual(0, standardOutput.Length);
        Assert.IsEmpty(curlServer.Written);
        Assert.IsEmpty(hookServer.Written);
    }

    [TestMethod]
    [DataRow("-sS")]
    [DataRow("-sSZ")]
    public async Task RunAsync_RefusedExtensionOptionValue_ExitsTwoWithTheSameLines(string switches)
    {
        int exitCode = await RunRefusingPipeValueAsync(switches, "--test-pipe", "bad", "http://127.0.0.1:20602/", "http://127.0.0.1:20602/");

        Assert.AreEqual(2, exitCode);
        Assert.AreEqual(
            "curl: --test-pipe needs a pipe name, not 'bad'\n"
                + "curl: try 'curl --help' or 'curl --manual' for more information\n",
            StandardErrorText.ReplaceLineEndings("\n"));
        Assert.AreEqual(0, standardOutput.Length);
        Assert.IsEmpty(curlServer.Written);
        Assert.IsEmpty(hookServer.Written);
    }

    [TestMethod]
    public async Task RunAsync_ParallelWithTwoConnectionHookOptions_ExitsTwo()
    {
        int exitCode = await RunAsync("-sSZ", "--test-pipe", "p1", "--test-tunnel", "http://127.0.0.1:20602/", "http://127.0.0.1:20602/");

        Assert.AreEqual(2, exitCode);
        Assert.Contains("--test-pipe and --test-tunnel", StandardErrorText);
        Assert.IsEmpty(curlServer.Written);
        Assert.IsEmpty(hookServer.Written);
    }

    [TestMethod]
    public async Task RunAsync_ParallelWithALaterGroupRefused_PerformsTheGroupBeforeItAndExitsTwo()
    {
        int exitCode = await RunRefusingPipeValueAsync("-sSZ", "http://127.0.0.1:20602/", "--next", "-sS", "--test-pipe", "bad", "http://127.0.0.1:20602/");

        Assert.AreEqual(2, exitCode);
        Assert.AreEqual("curl", Encoding.UTF8.GetString(standardOutput.ToArray()));
        Assert.Contains("--test-pipe needs a pipe name", StandardErrorText);
    }

    private Task<int> RunRefusingPipeValueAsync(params string[] arguments) =>
        CurlComposition.CreateRunner(
                standardOutput,
                standardError,
                new MemoryStream(),
                curlServer,
                curlDatagrams,
                extensionOptions: [PipeOption],
                extensionConnectionHookActivators:
                [
                    values => values.ValueOf(PipeOption) is { } pipe
                        ? throw new ArgumentException($"--test-pipe needs a pipe name, not '{pipe}'", nameof(values))
                        : null,
                ])
            .RunAsync(arguments);

    [TestMethod]
    public void ExtensionConnectionHooksOf_CurlSocketOptionWithoutHook_ActivatesNoHook()
    {
        CommandLineOptions options = CommandLineParser.Parse(["--unix-socket", "/tmp/curl.sock", "http://127.0.0.1/"]).Options!;

        Assert.IsNull(CurlComposition.ExtensionConnectionHooksOf(options, [ActivatedByPipe, ActivatedByTunnel]).Hook);
    }

    [TestMethod]
    public async Task RunAsync_NoExtensionOptionGiven_TransfersOverCurlsConnector()
    {
        int exitCode = await RunAsync("-sS", "http://127.0.0.1:20602/");

        Assert.AreEqual(0, exitCode, StandardErrorText);
        Assert.AreEqual("curl", Encoding.UTF8.GetString(standardOutput.ToArray()));
        Assert.IsEmpty(hookServer.Written);
    }

    [TestMethod]
    public void ExtensionConnectionHooksOf_ActivatorThrowsPlainArgumentException_IsReportedAsAnOptionErrorWithoutTheParameterSuffix()
    {
        ExtensionOptionConflictException failure = Assert.ThrowsExactly<ExtensionOptionConflictException>(() => CurlComposition.ExtensionConnectionHooksOf(
            new CommandLineOptions(),
            [_ => throw new ArgumentException("--ssh-jump needs user@host[:port], not 'nohost'", "values")]));

        Assert.AreEqual("--ssh-jump needs user@host[:port], not 'nohost'", failure.Message);
    }

    [TestMethod]
    public void ExtensionConnectionHooksOf_ActivatorThrowsArgumentNull_IsNotReportedAsAnOptionConflict()
    {
        ArgumentNullException failure = Assert.ThrowsExactly<ArgumentNullException>(() => CurlComposition.ExtensionConnectionHooksOf(
            new CommandLineOptions(),
            [_ => throw new ArgumentNullException("extensionBug")]));

        Assert.AreEqual("extensionBug", failure.ParamName);
    }

    [TestMethod]
    public void ExtensionConnectionHooksOf_NoExtensionOptionGiven_PassesNoConnectorToTheEngine()
    {
        ConnectionHooks hooks = CurlComposition.ExtensionConnectionHooksOf(new CommandLineOptions(), [ActivatedByPipe, ActivatedByTunnel]);

        Assert.IsNull(hooks.Hook);
        Assert.IsNull(CurlComposition.ExtensionConnectorOf(hooks, CurlTls));
        Assert.IsNull(CurlComposition.ExtensionDatagramConnectorOf(hooks));
        Assert.IsNull(CurlComposition.ExtensionConnectorOf(null, CurlTls));
        Assert.IsNull(CurlComposition.ExtensionDatagramConnectorOf(null));
        Assert.IsNull(CurlComposition.ExtensionConnectionHooksOf(new CommandLineOptions()).Hook);
    }

    [TestMethod]
    public void ExtensionDatagramConnectorOf_HookActivated_GivesTheHooksDatagramConnector()
    {
        ConnectionHooks hooks = CurlComposition.ExtensionConnectionHooksOf(new CommandLineOptions(), [_ => new ConnectorReplacingHook(TunnelOption, hookServer)]);

        Assert.AreSame(curlDatagrams, CurlComposition.ExtensionDatagramConnectorOf(hooks)!(curlDatagrams));
        Assert.AreSame(hookServer, CurlComposition.ExtensionConnectorOf(hooks, CurlTls)!(curlServer));
    }

    // ADR-1703: the overload the handlers use, which also names a check that refused the DNS resolver.
    [TestMethod]
    public void ExtensionDatagramConnectorOf_WithChecks_WrapsTheHooksConnectorOnlyWhileACheckIsActive()
    {
        ConnectionHooks hooks = CurlComposition.ExtensionConnectionHooksOf(new CommandLineOptions(), [_ => new ConnectorReplacingHook(TunnelOption, hookServer)]);
        CertificateCheckHooks active = CertificateCheckHooks.ActivatedBy(ExtensionOptionValues.None, [_ => new AcceptingCheck()]);

        Assert.IsNull(CurlComposition.ExtensionDatagramConnectorOf(null, null));
        Assert.IsNull(CurlComposition.ExtensionDatagramConnectorOf(null, CertificateCheckHooks.None));
        Assert.AreSame(curlDatagrams, CurlComposition.ExtensionDatagramConnectorOf(hooks, CertificateCheckHooks.None)!(curlDatagrams));
        Assert.AreNotSame(curlDatagrams, CurlComposition.ExtensionDatagramConnectorOf(hooks, active)!(curlDatagrams));
        Assert.AreNotSame(curlDatagrams, CurlComposition.ExtensionDatagramConnectorOf(null, active)!(curlDatagrams));
    }

    [TestMethod]
    public void ExtensionConnectorOf_HookActivated_HandsTheHookTheGroupsTlsProvider()
    {
        TlsProviderRecordingHook hook = new(TunnelOption, hookServer);
        ConnectionHooks hooks = CurlComposition.ExtensionConnectionHooksOf(new CommandLineOptions(), [_ => hook]);

        IConnector connector = CurlComposition.ExtensionConnectorOf(hooks, CurlTls)!(curlServer);

        Assert.AreSame(hookServer, connector);
        Assert.AreSame(CurlTls, hook.GivenTlsProvider);
    }

    // BL-7239 (ADR-1827): -k is for the origin; only --proxy-insecure turns off an HTTPS forward proxy's check.
    [TestMethod]
    [DataRow("-k", false, true)]
    [DataRow("--proxy-insecure", true, false)]
    public async Task CreateTransferDispatch_ConnectionHook_IsHandedAProviderThatJudgesTheProxyByTheProxyOptions(string option, bool isProxyAccepted, bool isOriginAccepted)
    {
        CommandLineOptions options = CommandLineParser.Parse([option, "http://127.0.0.1/"]).Options!;
        TlsProviderRecordingHook hook = new(TunnelOption, hookServer);
        ConnectionHooks hooks = CurlComposition.ExtensionConnectionHooksOf(options, [_ => hook]);
        CurlTransports transports = EngineComposition.CreateTransports(EasyOptionsFromCommandLine.ToolOptionsOf(options), EasyOptionsFromCommandLine.NetworkOf(options), EasyOptionsFromCommandLine.TlsOf(options), EasyOptionsFromCommandLine.HttpOf(options), EasyOptionsFromCommandLine.ProxyOf(options), EasyOptionsFromCommandLine.AuthenticationOf(options));
        ConnectTarget origin = new("proxy.example", 443, true);
        ReadOnlyMemory<byte>[] chain = [SelfSignedCertificate()];

        await using TransferDispatch dispatch = CurlComposition.CreateTransferDispatch(transports, extensionConnectionHooks: hooks);

        Assert.AreEqual(isProxyAccepted, hook.GivenTlsProvider!.TrustedFor(origin with { IsForwardProxy = true }).VerifyServerCertificateChain(chain, origin.Host).IsAccepted);
        Assert.AreEqual(isOriginAccepted, hook.GivenTlsProvider.TrustedFor(origin).VerifyServerCertificateChain(chain, origin.Host).IsAccepted);
    }

    // ADR-1815 (EXT-268): what an extension requests of its own goes through the tunnel its transfer goes through.
    [TestMethod]
    [DataRow(true, DisplayName = "a tunnel")]
    [DataRow(false, DisplayName = "no connection hook")]
    public async Task RunAsync_WithATransferHook_LendsItTheConnectorOfTheActivatedConnectionHook(bool isTunnelled)
    {
        ServicesRecordingHook transferHook = new();

        int exitCode = await CurlComposition.CreateRunner(
                standardOutput,
                standardError,
                new MemoryStream(),
                curlServer,
                curlDatagrams,
                extensionOptions: [PipeOption, TunnelOption],
                extensionTransferHookActivators: [_ => transferHook],
                extensionConnectionHookActivators: [ActivatedByTunnel])
            .RunAsync(isTunnelled ? ["-sS", "--test-tunnel", "http://127.0.0.1:20602/"] : ["-sS", "http://127.0.0.1:20602/"]);

        Assert.AreEqual(0, exitCode, StandardErrorText);
        Assert.AreSame(isTunnelled ? hookServer : curlServer, transferHook.Services!.Connector);
    }

    // ADR-2064 (BL-7737): a hook that carries the transfer itself goes over the connection hook's connector, while its
    // own requests to other hosts keep curl's past a hook that reaches one endpoint only (ADR-1815).
    [TestMethod]
    public async Task RunAsync_WithAOneEndpointHook_LendsATransferHookItAsTheTransfersConnectorOnly()
    {
        ServicesRecordingHook transferHook = new();

        int exitCode = await CurlComposition.CreateRunner(
                standardOutput,
                standardError,
                new MemoryStream(),
                curlServer,
                curlDatagrams,
                extensionOptions: [PipeOption],
                extensionTransferHookActivators: [_ => transferHook],
                extensionConnectionHookActivators: [_ => new OneEndpointHook(PipeOption, hookServer)])
            .RunAsync(["-sS", "--test-pipe", "x", "http://127.0.0.1:20602/"]);

        Assert.AreEqual(0, exitCode, StandardErrorText);
        Assert.AreSame(curlServer, transferHook.Services!.Connector);
        Assert.AreSame(hookServer, transferHook.Services.TransferConnector);
    }

    private static byte[] SelfSignedCertificate()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        CertificateRequest request = new("CN=proxy.example", key, HashAlgorithmName.SHA256);
        using X509Certificate2 certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return certificate.RawData;
    }

    private IConnectionHook? ActivatedByPipe(ExtensionOptionValues values) =>
        values.ValueOf(PipeOption) is not null ? new ConnectorReplacingHook(PipeOption, hookServer) : null;

    private IConnectionHook? ActivatedByTunnel(ExtensionOptionValues values) =>
        values.ValueOf(TunnelOption) is not null ? new ConnectorReplacingHook(TunnelOption, hookServer) : null;

    private Task<int> RunAsync(params string[] arguments) =>
        CurlComposition.CreateRunner(
                standardOutput,
                standardError,
                new MemoryStream(),
                curlServer,
                curlDatagrams,
                extensionOptions: [PipeOption, TunnelOption],
                extensionConnectionHookActivators: [ActivatedByPipe, ActivatedByTunnel])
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

    private sealed class ConnectorReplacingHook(ExtensionOption option, IConnector connector) : IConnectionHook
    {
        public ExtensionOption Option => option;

        public IConnector ConnectorOver(IConnector curlConnector) => connector;
    }

    private sealed class OneEndpointHook(ExtensionOption option, IConnector connector) : IConnectionHook
    {
        public ExtensionOption Option => option;

        public bool ReachesOneEndpointOnly => true;

        public IConnector ConnectorOver(IConnector curlConnector) => connector;
    }

    private sealed class TlsProviderRecordingHook(ExtensionOption option, IConnector connector) : IConnectionHook
    {
        public ExtensionOption Option => option;

        public ITlsProvider? GivenTlsProvider { get; private set; }

        public IConnector ConnectorOver(IConnector curlConnector) => connector;

        public IConnector ConnectorOver(IConnector curlConnector, ITlsProvider curlTlsProvider)
        {
            GivenTlsProvider = curlTlsProvider;
            return connector;
        }
    }

    private sealed class UnusedTlsProvider : ITlsProvider
    {
        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
            throw new NotSupportedException("never authenticates");
    }

    private sealed class AcceptingCheck : ICertificateCheckHook
    {
        public ExtensionOption Option => TunnelOption;

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken) =>
            ValueTask.FromResult<string?>(null);
    }
}
