namespace Curl.Extension.Abstractions.Certificates;

/// <summary>
/// Pins how a handshake an extension runs itself is put to the certificate checks (ADR-1695): curl's verdict first,
/// then every check with the server's port and transport; and that the synchronous verification alone refuses.
/// </summary>
[TestClass]
public sealed class HandshakeCertificateChecksTests
{
    private const string Host = "doq.example";

    private static readonly ExtensionOption Dane = new("example-dane", ExtensionOptionArgument.None, "Check the chain against TLSA records");

    private static readonly ExtensionOption Ct = new("example-ct", ExtensionOptionArgument.None, "Require Certificate Transparency");

    private static readonly IReadOnlyList<ReadOnlyMemory<byte>> Chain = [new byte[] { 0x30, 0x01 }];

    [TestMethod]
    public void VerifyServerCertificateChain_UnderChecks_RefusesAChainCurlAcceptsNamingTheOptions()
    {
        ServerCertificateChainVerdict verdict = Checking(ServerCertificateChainVerdict.Accepted, new TransportHook(Dane, null), new TransportHook(Ct, null)).VerifyServerCertificateChain(Chain, Host);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, verdict.ExitCode);
        Assert.AreEqual("--example-dane and --example-ct cannot check the server certificate of this connection", verdict.ErrorMessage);
    }

    [TestMethod]
    public void VerifyServerCertificateChain_UnderChecks_GivesCurlsRefusalBack()
    {
        ServerCertificateChainVerdict refused = ServerCertificateChainVerdict.Rejected(CurlExitCode.SslPinnedPubKeyNotMatch, "pin");

        Assert.AreSame(refused, Checking(refused, new TransportHook(Dane, null)).VerifyServerCertificateChain(Chain, Host));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void VerifyChainBeforeChecks_WithOrWithoutChecks_GivesCurlsVerdictWithoutAskingAHook(bool isCheckActive)
    {
        TransportHook hook = new(Dane, "refused");
        ITlsProvider provider = isCheckActive ? Checking(ServerCertificateChainVerdict.Accepted, hook) : new VerdictTlsProvider(ServerCertificateChainVerdict.Accepted);

        Assert.AreSame(ServerCertificateChainVerdict.Accepted, provider.VerifyChainBeforeChecks(Chain, Host));
        Assert.IsNull(hook.Given);
    }

    [TestMethod]
    [DataRow(ServerTransport.Tcp)]
    [DataRow(ServerTransport.Udp)]
    public async Task RefusalOfChecksAsync_ACheckRefuses_GivesItsMessageAndHandsItTheChainHostPortAndTransport(ServerTransport transport)
    {
        TransportHook hook = new(Dane, "no TLSA record matches");

        string? refusal = await Checking(ServerCertificateChainVerdict.Accepted, hook).RefusalOfChecksAsync(Chain, Host, 853, transport, CancellationToken.None);

        Assert.AreEqual("no TLSA record matches", refusal);
        Assert.AreEqual((Chain, Host, (int?)853, transport), hook.Given);
    }

    [TestMethod]
    public async Task RefusalOfChecksAsync_ACheckThatIgnoresTheTransport_IsAskedAsForATcpServer()
    {
        ITlsProvider checking = Checking(ServerCertificateChainVerdict.Accepted, new TransportHook(Dane, null), new TransportIgnoringHook());

        Assert.AreEqual($"{Host}:853", await checking.RefusalOfChecksAsync(Chain, Host, 853, ServerTransport.Udp, CancellationToken.None));
    }

    [TestMethod]
    public async Task RefusalOfChecksAsync_EveryCheckLetsTheChainStandOrNoneIsActive_GivesNull()
    {
        Assert.IsNull(await Checking(ServerCertificateChainVerdict.Accepted, new TransportHook(Dane, null)).RefusalOfChecksAsync(Chain, Host, 853, ServerTransport.Udp, CancellationToken.None));
        Assert.IsNull(await new VerdictTlsProvider(ServerCertificateChainVerdict.Accepted).RefusalOfChecksAsync(Chain, Host, 853, ServerTransport.Udp, CancellationToken.None));
    }

    [TestMethod]
    public void TermsOfOwnTls12Handshake_UnderChecks_AreCurls()
    {
        using OwnHandshakeTerms terms = Checking(ServerCertificateChainVerdict.Accepted, new TransportHook(Dane, null)).TermsOfOwnTls12Handshake([0xC02B]);

        Assert.AreEqual(CurlExitCode.SslCipher, terms.ExitCode);
        Assert.AreEqual("0xC02B", terms.ErrorMessage);
    }

    [TestMethod]
    public void TermsOfOwnQuicHandshake_UnderChecks_AreCurls()
    {
        using OwnHandshakeTerms terms = Checking(ServerCertificateChainVerdict.Accepted, new TransportHook(Dane, null)).TermsOfOwnQuicHandshake();

        Assert.AreEqual(CurlExitCode.SslCertProblem, terms.ExitCode);
    }

    private static ITlsProvider Checking(ServerCertificateChainVerdict curls, params ICertificateCheckHook[] hooks) =>
        CertificateCheckHooks.ActivatedBy(ExtensionOptionValues.None, [.. hooks.Select(hook => (Func<ExtensionOptionValues, ICertificateCheckHook?>)(_ => hook))])
            .TlsProviderOver(new VerdictTlsProvider(curls));

    private sealed class TransportHook(ExtensionOption option, string? refusal) : ICertificateCheckHook
    {
        public ExtensionOption Option => option;

        public (IReadOnlyList<ReadOnlyMemory<byte>> Chain, string Host, int? Port, ServerTransport Transport)? Given { get; private set; }

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken) =>
            throw new AssertFailedException("the transport was dropped");

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, ServerTransport transport, CancellationToken cancellationToken)
        {
            Given = (peerCertificates, host, port, transport);
            return ValueTask.FromResult(refusal);
        }
    }

    private sealed class TransportIgnoringHook : ICertificateCheckHook
    {
        public ExtensionOption Option => Ct;

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken) =>
            ValueTask.FromResult<string?>($"{host}:{port}");
    }

    private sealed class VerdictTlsProvider(ServerCertificateChainVerdict verdict) : ITlsProvider
    {
        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ServerCertificateChainVerdict VerifyServerCertificateChain(IReadOnlyList<ReadOnlyMemory<byte>> certificates, string targetHost) => verdict;

        public OwnHandshakeTerms TermsOfOwnTls12Handshake(IReadOnlyList<ushort> runnableCipherSuites) =>
            OwnHandshakeTerms.Refused(CurlExitCode.SslCipher, $"0x{runnableCipherSuites[0]:X4}");

        public OwnHandshakeTerms TermsOfOwnQuicHandshake() => OwnHandshakeTerms.Refused(CurlExitCode.SslCertProblem, "quic");
    }
}
