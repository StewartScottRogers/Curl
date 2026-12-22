using System.Net;

namespace Curl.Extension.Abstractions.Certificates;

/// <summary>Pins how the checking connector judges a kept connection an earlier transfer secured in place (BL-7062, ADR-1715).</summary>
[TestClass]
public sealed class KeptTlsUpgradeCheckTests
{
    private static readonly ExtensionOption Option = new("example-check", ExtensionOptionArgument.None, "Example check");

    private static readonly ConnectTarget Target = new("ftp.example.com", 2121, UseTls: false);

    [TestMethod]
    public async Task ConnectAsync_KeptUpgradeTheCheckRefuses_ClosesItAndConnectsAnew()
    {
        IReadOnlyList<ReadOnlyMemory<byte>> chain = ChainOf(1);
        KeptConnection first = new(chain);
        KeptConnection second = new(ChainOf(2));
        ConnectResult fresh = ConnectResult.Connected(new KeptConnection(null));
        RecordingCheck check = new("refused");

        ConnectResult result = await ConnectorOver(check, Reused(first), Reused(second), fresh).ConnectAsync(Target, CancellationToken.None);

        Assert.AreSame(fresh, result);
        Assert.IsTrue(first.IsDisposed);
        Assert.IsTrue(second.IsDisposed);
        Assert.HasCount(2, check.Given);
        Assert.AreEqual((chain, "ftp.example.com", (int?)2121), check.Given[0]);
    }

    [TestMethod]
    public async Task ConnectAsync_KeptUpgradeTheCheckAccepts_ReusesItAndChecksItOnceWithItsPort()
    {
        KeptConnection kept = new(ChainOf(1));
        ConnectResult reused = Reused(kept);
        RecordingCheck check = new(null);
        CertificateCheckHooks hooks = HooksOf(check);
        IConnector connector = hooks.ConnectorOver(new QueuedConnector(reused, reused));

        ConnectResult first = await connector.ConnectAsync(Target, CancellationToken.None);
        ConnectResult second = await connector.ConnectAsync(Target, CancellationToken.None);

        Assert.AreSame(reused, first);
        Assert.AreSame(reused, second);
        Assert.HasCount(1, check.Given);
        Assert.IsFalse(kept.IsDisposed);
    }

    [TestMethod]
    public async Task ConnectAsync_KeptUpgradeTheCheckAccepts_HasItsDataConnectionCheckedWithItsPort()
    {
        KeptConnection kept = new(ChainOf(1));
        RecordingCheck check = new(null);
        CertificateCheckHooks hooks = HooksOf(check);
        await hooks.ConnectorOver(new QueuedConnector(Reused(kept))).ConnectAsync(Target, CancellationToken.None);
        ITlsProvider provider = hooks.TlsProviderOver(new FixedTlsProvider(ConnectResult.Connected(new KeptConnection(null), null, peerCertificates: ChainOf(2))));

        await provider.AuthenticateAsClientResumingSessionOfAsync(new KeptConnection(null), kept.Session!.TlsUpgrade!.Connection, "ftp.example.com", NoTransferEvents.Instance, CancellationToken.None);

        Assert.HasCount(2, check.Given);
        Assert.AreEqual(2121, check.Given[1].Port);
    }

    [TestMethod]
    public async Task ConnectAsync_KeptUpgradeWithoutAChain_IsCheckedEachTimeAndNeverTakenAsAccepted()
    {
        ConnectResult reused = Reused(new KeptConnection([]));
        RecordingCheck check = new(null);
        IConnector connector = ConnectorOver(check, reused, reused);

        await connector.ConnectAsync(Target, CancellationToken.None);
        await connector.ConnectAsync(Target, CancellationToken.None);

        Assert.HasCount(2, check.Given);
        Assert.IsEmpty(check.Given[0].Chain);
    }

    [TestMethod]
    public async Task ConnectAsync_KeptConnectionWhoseSessionHasNoUpgrade_IsReusedUnchecked()
    {
        ConnectResult reused = Reused(new KeptConnection(null));
        RecordingCheck check = new("refused");

        ConnectResult result = await ConnectorOver(check, reused).ConnectAsync(Target, CancellationToken.None);

        Assert.AreSame(reused, result);
        Assert.IsEmpty(check.Given);
    }

    private static IReadOnlyList<ReadOnlyMemory<byte>> ChainOf(byte certificate) => [new byte[] { certificate }];

    private static ConnectResult Reused(KeptConnection connection) => ConnectResult.Connected(connection, null, isReused: true);

    private static CertificateCheckHooks HooksOf(RecordingCheck check) => CertificateCheckHooks.ActivatedBy(ExtensionOptionValues.None, [_ => check]);

    private static IConnector ConnectorOver(RecordingCheck check, params ConnectResult[] results) => HooksOf(check).ConnectorOver(new QueuedConnector(results));

    private sealed class RecordingCheck(string? refusal) : ICertificateCheckHook
    {
        public ExtensionOption Option => KeptTlsUpgradeCheckTests.Option;

        public List<(IReadOnlyList<ReadOnlyMemory<byte>> Chain, string Host, int? Port)> Given { get; } = [];

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken)
        {
            Given.Add((peerCertificates, host, port));
            return ValueTask.FromResult(refusal);
        }
    }

    private sealed class QueuedConnector(params ConnectResult[] results) : IConnector
    {
        private readonly Queue<ConnectResult> remaining = new(results);

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) => ValueTask.FromResult(remaining.Dequeue());
    }

    private sealed class FixedTlsProvider(ConnectResult result) : ITlsProvider
    {
        public ServerCertificateChainVerdict VerifyServerCertificateChain(IReadOnlyList<ReadOnlyMemory<byte>> certificates, string targetHost) => throw new NotSupportedException();

        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) => ValueTask.FromResult(result);
    }

    /// <summary>A plaintext connection whose session holds the upgrade with the given chain, or no upgrade for <see langword="null" />.</summary>
    private sealed class KeptConnection : IConnection
    {
        public KeptConnection(IReadOnlyList<ReadOnlyMemory<byte>>? upgradeChain) => Session = new KeptSession(upgradeChain);

        public IConnectionSession? Session { get; }

        public bool IsDisposed { get; private set; }

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask FlushAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class KeptSession(IReadOnlyList<ReadOnlyMemory<byte>>? upgradeChain) : IConnectionSession
    {
        public InPlaceTlsUpgrade? TlsUpgrade { get; } = upgradeChain is null ? null : new InPlaceTlsUpgrade(new KeptConnection(null), upgradeChain);

        public ValueTask ShutDownAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
