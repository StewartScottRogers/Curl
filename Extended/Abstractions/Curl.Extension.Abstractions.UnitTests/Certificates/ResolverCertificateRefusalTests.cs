using System.Net;

namespace Curl.Extension.Abstractions.Certificates;

/// <summary>
/// A check that refuses the DNS resolver's own server is named in the failure of the connect that needed the resolver
/// (ADR-1703): the resolver answers no address, so without it the message would not say why.
/// </summary>
[TestClass]
public sealed class ResolverCertificateRefusalTests
{
    private static readonly ExtensionOption Dane = new("example-dane", ExtensionOptionArgument.None, "Check the chain against TLSA records");

    private static readonly ConnectTarget Origin = new("site.example", 443, UseTls: true);

    private static readonly ConnectTarget ResolverServer = new("dns.example", 853, UseTls: true);

    [TestMethod]
    [DataRow(CurlExitCode.CouldntResolveHost, "host")]
    [DataRow(CurlExitCode.CouldntResolveProxy, "proxy")]
    public async Task ConnectAsync_ACheckRefusedTheResolversServer_NamesItsOptionInTheMessage(CurlExitCode exitCode, string subject)
    {
        CertificateCheckHooks checks = Checks("no TLSA record matches");
        IConnector connector = checks.ConnectorOver(new ResolvingConnector(checks, ConnectResult.Failed(exitCode, $"Could not resolve {subject}: site.example")));

        ConnectResult result = await connector.ConnectAsync(Origin, CancellationToken.None);

        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual($"Could not resolve {subject}: site.example (DNS resolver refused: --example-dane: no TLSA record matches)", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ConnectAsync_ARefusalThatNamesItsOption_IsNotNamedTwice()
    {
        CertificateCheckHooks checks = Checks("--example-dane: no TLSA record matches");
        IConnector connector = checks.ConnectorOver(new ResolvingConnector(checks, ConnectResult.Failed(CurlExitCode.CouldntResolveHost, "Could not resolve host: site.example")));

        ConnectResult result = await connector.ConnectAsync(Origin, CancellationToken.None);

        Assert.AreEqual("Could not resolve host: site.example (DNS resolver refused: --example-dane: no TLSA record matches)", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ConnectAsync_TwoOfTheResolversConnectionsRefused_NamesTheFirst()
    {
        int refusals = 0;
        CertificateCheckHooks checks = Checks(() => $"refusal {++refusals}");
        IConnector connector = checks.ConnectorOver(new ResolvingConnector(checks, ConnectResult.Failed(CurlExitCode.CouldntResolveHost, "Could not resolve host: site.example")) { ResolverConnects = 2 });

        ConnectResult result = await connector.ConnectAsync(Origin, CancellationToken.None);

        Assert.AreEqual(2, refusals);
        Assert.AreEqual("Could not resolve host: site.example (DNS resolver refused: --example-dane: refusal 1)", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ConnectAsync_AnotherFailureAfterARefusedResolverConnection_KeepsItsMessage()
    {
        CertificateCheckHooks checks = Checks("refused");
        ConnectResult refusedByServer = ConnectResult.Failed(CurlExitCode.CouldntConnect, "Failed to connect to site.example:443");

        Assert.AreSame(refusedByServer, await checks.ConnectorOver(new ResolvingConnector(checks, refusedByServer)).ConnectAsync(Origin, CancellationToken.None));
    }

    [TestMethod]
    public async Task ConnectAsync_AnUnresolvedHostWithNoRefusal_KeepsItsMessage()
    {
        CertificateCheckHooks checks = Checks("refused");
        ConnectResult unresolved = ConnectResult.Failed(CurlExitCode.CouldntResolveHost, "Could not resolve host: site.example");

        // The first connect's refusal does not reach the second, whose resolver was not refused.
        await checks.ConnectorOver(new ResolvingConnector(checks, unresolved)).ConnectAsync(Origin, CancellationToken.None);
        Assert.AreSame(unresolved, await checks.ConnectorOver(new ResolvingConnector(checks, unresolved) { ResolverConnects = 0 }).ConnectAsync(Origin, CancellationToken.None));
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_ACheckRefusedTheResolversServer_NamesItsOptionInTheMessage()
    {
        CertificateCheckHooks checks = Checks("no TLSA record matches");
        IConnector connector = checks.ConnectorOver(new ResolvingConnector(checks, ConnectResult.Failed(CurlExitCode.CouldntResolveHost, "Could not resolve host: site.example")));

        MultiplexedConnectResult result = await connector.ConnectMultiplexedAsync(Origin, CancellationToken.None);
        ConnectResult session = await connector.ConnectMultiplexedSessionAsync(Origin, _ => throw new AssertFailedException("Nothing was connected."), CancellationToken.None);

        const string Named = "Could not resolve host: site.example (DNS resolver refused: --example-dane: no TLSA record matches)";
        Assert.AreEqual((CurlExitCode.CouldntResolveHost, Named), (result.ExitCode, result.ErrorMessage));
        Assert.AreEqual((CurlExitCode.CouldntResolveHost, Named), (session.ExitCode, session.ErrorMessage));
    }

    [TestMethod]
    public async Task DatagramConnectorOver_ACheckRefusedTheResolversServer_NamesItsOptionInTheMessage()
    {
        CertificateCheckHooks checks = Checks("no TLSA record matches");
        IDatagramConnector connector = checks.DatagramConnectorOver(new ResolvingDatagramConnector(checks));

        DatagramOpenResult result = await connector.OpenAsync("site.example", 69, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntResolveHost, result.ExitCode);
        Assert.AreEqual("Could not resolve host: site.example (DNS resolver refused: --example-dane: no TLSA record matches)", result.ErrorMessage);
        Assert.AreEqual("site.example", result.UnresolvedHost);
    }

    [TestMethod]
    public void DatagramConnectorOver_WithNoHook_GivesCurlsDatagramConnectorBack()
    {
        ResolvingDatagramConnector connector = new(CertificateCheckHooks.None);

        Assert.AreSame(connector, CertificateCheckHooks.None.DatagramConnectorOver(connector));
    }

    private static CertificateCheckHooks Checks(string refusal) => Checks(() => refusal);

    private static CertificateCheckHooks Checks(Func<string> refusal) =>
        CertificateCheckHooks.ActivatedBy(ExtensionOptionValues.None, [_ => new RefusingHook(refusal)]);

    // What a resolver does with a server of its own: connects through the group's checks, and finds nothing when that fails.
    private static async ValueTask AskResolverAsync(CertificateCheckHooks checks, CancellationToken cancellationToken)
    {
        ConnectResult server = await checks.ConnectorOver(new AcceptingConnector()).ConnectAsync(ResolverServer, cancellationToken);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, server.ExitCode);
    }

    private sealed class RefusingHook(Func<string> refusal) : ICertificateCheckHook
    {
        public ExtensionOption Option => Dane;

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken) =>
            ValueTask.FromResult<string?>(refusal());
    }

    private sealed class ResolvingConnector(CertificateCheckHooks checks, ConnectResult failure) : IConnector
    {
        public int ResolverConnects { get; init; } = 1;

        public async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            for (int connect = 0; connect < ResolverConnects; connect++)
            {
                await AskResolverAsync(checks, cancellationToken);
            }

            return failure;
        }

        public async ValueTask<MultiplexedConnectResult> ConnectMultiplexedAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            await AskResolverAsync(checks, cancellationToken);
            return MultiplexedConnectResult.Failed(failure.ExitCode, failure.ErrorMessage!);
        }

        public ValueTask<ConnectResult> ConnectMultiplexedSessionAsync(ConnectTarget target, Func<IMultiplexedConnection, IConnection> openSession, CancellationToken cancellationToken) =>
            ConnectAsync(target, cancellationToken);
    }

    private sealed class ResolvingDatagramConnector(CertificateCheckHooks checks) : IDatagramConnector
    {
        public async ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken)
        {
            await AskResolverAsync(checks, cancellationToken);
            return DatagramOpenResult.Failed(CurlExitCode.CouldntResolveHost, $"Could not resolve host: {host}").WithUnresolvedDestination(host, port, isNegativeDnsCacheEntry: false);
        }
    }

    private sealed class AcceptingConnector : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            ValueTask.FromResult(ConnectResult.Connected(new ClosableConnection(), null, peerCertificates: [new byte[] { 0x30, 0x01 }]));
    }

    private sealed class ClosableConnection : IConnection
    {
        public bool IsSecure => true;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => ValueTask.FromResult(0);

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => throw new AssertFailedException("Nothing is sent to a refused server.");

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
