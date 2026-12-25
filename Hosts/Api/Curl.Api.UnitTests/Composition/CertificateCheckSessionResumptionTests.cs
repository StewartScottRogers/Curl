using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.EngineContracts.Mime;
using Curl.Api.EngineContracts.Multi;
using Curl.Api.EngineContracts.Share;
using Curl.Api.EngineContracts.Url;
using Curl.Api.Errors;
using Curl.Conformance;
using Curl.Engine;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Networking;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Tls;
using TlsContentType = Curl.Tls.TlsContentType;

namespace Curl.Api.Composition;

/// <summary>
/// A client's second request to a server it holds a session ticket of (BL-7063, ADR-1690, ADR-1703): it resumes the
/// session, but not under a certificate check, which a resumed handshake would give no chain, so the check judges the
/// server's chain on both connections. The real engine runs over an in-memory TLS 1.3 server that closes after each
/// response, and the client's handles share their TLS sessions (<c>CURL_LOCK_DATA_SSL_SESSION</c>), without which each
/// request starts with none. An <c>ftps</c> transfer's data connection still resumes its own control connection's
/// session under a check (BL-7069, BL-7092), as a server that requires session reuse demands.
/// </summary>
[TestClass]
public sealed class CertificateCheckSessionResumptionTests
{
    private static readonly ExtensionOption CheckOption = new("mldsa-verify", ExtensionOptionArgument.None, "Stands for the check under test");

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task SendAsync_TwiceWithNoCheck_ResumesTheSessionOnTheSecondConnection()
    {
        ResumingServerDialer server = new();
        await using CurlClient client = ClientOver(server, new ChainCheck(null));

        await SendAsync(client);
        await SendAsync(client);

        CollectionAssert.AreEqual(new[] { false, true }, server.Resumed, "resumption is possible, so the tests below would meet it");
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task SendAsync_TwiceUnderACheckThatAcceptsTheChain_PassesBothWithAFullHandshakeEach()
    {
        ResumingServerDialer server = new();
        ChainCheck check = new(null);
        await using CurlClient client = ClientOver(server, check);

        await SendAsync(client, new KeyValuePair<string, string?>(CheckOption.Name, null));
        await SendAsync(client, new KeyValuePair<string, string?>(CheckOption.Name, null));

        CollectionAssert.AreEqual(new[] { false, false }, server.Resumed);
        CollectionAssert.AreEqual(new[] { 1, 1 }, check.CertificatesGiven);
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task SendAsync_UnderACheckAfterARequestWithoutOne_DoesNotResumeThatSession()
    {
        ResumingServerDialer server = new();
        ChainCheck check = new(null);
        await using CurlClient client = ClientOver(server, check);

        await SendAsync(client);
        await SendAsync(client, new KeyValuePair<string, string?>(CheckOption.Name, null));

        CollectionAssert.AreEqual(new[] { false, false }, server.Resumed);
        CollectionAssert.AreEqual(new[] { 1 }, check.CertificatesGiven);
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task SendAsync_TwiceUnderACheckThatRefusesTheChain_FailsBothWithItsRefusal()
    {
        ResumingServerDialer server = new();
        ChainCheck check = new("not signed with ML-DSA");
        await using CurlClient client = ClientOver(server, check);

        // A first request without the check leaves a session that could be resumed.
        await SendAsync(client);
        for (int request = 0; request < 2; request++)
        {
            CurlException refused = await Assert.ThrowsExactlyAsync<CurlException>(() => SendAsync(client, new KeyValuePair<string, string?>(CheckOption.Name, null)));

            Assert.AreEqual(CurlCode.PeerFailedVerification, refused.Code);
            Assert.Contains("not signed with ML-DSA", refused.Message);
        }

        CollectionAssert.AreEqual(new[] { 1, 1 }, check.CertificatesGiven);
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task SendAsync_FtpsUnderACheck_ResumesTheControlConnectionsSessionOnTheDataConnection()
    {
        ResumingServerDialer server = new();
        ChainCheck check = new(null);
        await using CurlClient client = ClientOver(server, check);

        await SendAsync(client, "ftps://localhost/file", new KeyValuePair<string, string?>(CheckOption.Name, null));

        CollectionAssert.AreEqual(new[] { false, true }, server.Resumed, "the control connection, then the data connection");
        Assert.AreEqual(1, check.CertificatesGiven[0]);
    }

    private Task SendAsync(CurlClient client, params KeyValuePair<string, string?>[] extensionOptions) =>
        SendAsync(client, "https://localhost/", extensionOptions);

    // The curves keep both kinds of request on the hand-built TLS client, whose sessions the engine keeps, on every platform.
    private async Task SendAsync(CurlClient client, string url, params KeyValuePair<string, string?>[] extensionOptions)
    {
        CurlResponse response = await client.SendAsync(
            new CurlRequest(HttpMethod.Get, url)
            {
                ExtensionOptions = extensionOptions,
                Tls = new CurlTlsOptions { EllipticCurves = "X25519", Origin = new CurlTlsPeerOptions { VerifyPeer = false, VerifyHost = false } },
            },
            TestContext.CancellationToken);
        using StreamReader body = new(response.Body);
        Assert.AreEqual("ok", await body.ReadToEndAsync(TestContext.CancellationToken));
    }

    private static CurlClient ClientOver(ResumingServerDialer server, ChainCheck check)
    {
        ExtensionHookActivation hooks = new([], [], [], [values => values.ValueOf(CheckOption) is null ? null : check]);
        ManagedCurlEngine engine = new(TimeProvider.System, null, dialing: new EngineDialing(server, new LoopbackResolver(), new UnusedDatagramConnector()), extensionHooksFor: hooks.HooksFor);
        return new CurlClient(new SessionSharingEngine(engine), new CurlClientOptions(), ownsEngine: true)
        {
            AcceptsExtensionOptions = true,
            ExtensionOptionReader = RequestExtensionOptionReader.For(_ => null),
            ExtensionHooks = hooks,
        };
    }

    /// <summary>The managed engine whose easy handles share one TLS session cache, which holds every ticket received before the handle was made.</summary>
    private sealed class SessionSharingEngine : ICurlEngine
    {
        private readonly ManagedCurlEngine engine;
        private readonly ManagedShareHandle share;

        public SessionSharingEngine(ManagedCurlEngine engine)
        {
            this.engine = engine;
            share = (ManagedShareHandle)engine.CreateShare();
            Assert.AreEqual(CurlShareCode.Ok, share.Share(CurlLockData.SslSession));
        }

        public CurlVersionInfo VersionInfo => engine.VersionInfo;

        public IEasyTransfer CreateEasy()
        {
            // The cache takes in the tickets its connections received when it is listed.
            _ = share.TlsSessions.ListSessions();
            IEasyTransfer easy = engine.CreateEasy();
            easy.Options = easy.Options with { Behaviour = easy.Options.Behaviour with { Share = share } };
            return easy;
        }

        public IMultiTransfer CreateMulti() => engine.CreateMulti();

        public IShareHandle CreateShare() => engine.CreateShare();

        public ICurlUrlHandle CreateUrl() => engine.CreateUrl();

        public IMimeBuilder CreateMime() => engine.CreateMime();

        public ICurlFormBuilder CreateForm() => engine.CreateForm();

        public ValueTask DisposeAsync() => engine.DisposeAsync();
    }

    /// <summary>A check that, as every registered one does, refuses a connection that brings no certificate, and otherwise gives its answer.</summary>
    private sealed class ChainCheck(string? refusal) : ICertificateCheckHook
    {
        public List<int> CertificatesGiven { get; } = [];

        public ExtensionOption Option => CheckOption;

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken)
        {
            CertificatesGiven.Add(peerCertificates.Count);
            return ValueTask.FromResult(peerCertificates.Count == 0 ? "the server sent no certificate" : refusal);
        }
    }

    /// <summary>
    /// Dials a TLS 1.3 server that sends a session ticket on each connection and resumes any of them. It answers one HTTP
    /// request on port 443, serves a two-byte file as implicit FTPS on port 990 and sends that file on port 2000.
    /// </summary>
    private sealed class ResumingServerDialer : ITcpDialer
    {
        private readonly TestServerCredential credential = TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256);
        private readonly Dictionary<string, byte[]> tickets = [];
        private readonly TaskCompletionSource fileSent = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int connections;

        /// <summary>Gets whether each connection whose handshake completed resumed a session, in order.</summary>
        public List<bool> Resumed { get; } = [];

        public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken)
        {
            (InMemoryDuplexStream client, InMemoryDuplexStream server) = InMemoryDuplexStream.CreatePair();
            byte number = (byte)++connections;
            _ = Task.Run(() => ServeAsync(server, number, endPoint.Port), CancellationToken.None);
            IPEndPoint local = new(IPAddress.Loopback, 50000);
            return ValueTask.FromResult(new DialedTcpConnection(new StreamConnection(client, endPoint, local), local));
        }

        public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            DialAsync(endPoint, cancellationToken);

        public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
            throw new AssertFailedException("No Unix socket is dialled.");

        private async Task ServeAsync(InMemoryDuplexStream transport, byte number, int port)
        {
            await using InMemoryDuplexStream open = transport;
            Tls13TestServer server = new(credential) { Tickets = tickets };
            Tls13RecordTestServer records = new(open, server);
            await records.HandshakeAsync();
            Resumed.Add(server.IsResumed);
            byte[] ticket = [7, 0, 6, 3, number];
            byte[] nonce = [number];
            tickets[Convert.ToHexString(ticket)] = server.ResumptionPreSharedKey(nonce);
            await records.SendAsync(TlsContentType.Handshake, new NewSessionTicket(7200, 0, nonce, ticket, []).Encode());

            if (port == 990)
            {
                await ServeFtpControlAsync(records);
                return;
            }

            if (port == 2000)
            {
                await records.SendAsync(TlsContentType.ApplicationData, Encoding.ASCII.GetBytes("ok"));
                await records.SendAsync(TlsContentType.Alert, [1, 0]);
                fileSent.SetResult();
                return;
            }

            // A check that refuses the server closes the connection before any request.
            if (await records.ReceiveAsync() is { Type: TlsContentType.ApplicationData })
            {
                await records.SendAsync(TlsContentType.ApplicationData, Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Length: 2\r\n\r\nok"));
            }
        }

        // Each command arrives in a record of its own, since the client waits for a reply before the next.
        private async Task ServeFtpControlAsync(Tls13RecordTestServer records)
        {
            await ReplyAsync(records, "220 ready");
            while (await records.ReceiveAsync() is { Type: TlsContentType.ApplicationData } command)
            {
                string verb = Encoding.ASCII.GetString(command.Content).Split(' ', '\r')[0];
                await ReplyAsync(records, verb switch
                {
                    "USER" => "331 password",
                    "PASS" => "230 logged in",
                    "PWD" => "257 \"/\"",
                    "EPSV" => "229 Entering Extended Passive Mode (|||2000|)",
                    "SIZE" => "213 2",
                    "RETR" => "150 sending",
                    _ => "200 ok",
                });
                if (verb == "RETR")
                {
                    await fileSent.Task;
                    await ReplyAsync(records, "226 sent");
                }
            }
        }

        private static Task ReplyAsync(Tls13RecordTestServer records, string reply) =>
            records.SendAsync(TlsContentType.ApplicationData, Encoding.ASCII.GetBytes(reply + "\r\n"));
    }


    private sealed class LoopbackResolver : IDnsResolver
    {
        public ValueTask<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<IPAddress>>([IPAddress.Loopback]);
    }

    private sealed class UnusedDatagramConnector : IDatagramConnector
    {
        public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken) =>
            throw new AssertFailedException("No datagram channel is opened.");
    }
}
