namespace Curl.Tls;

/// <summary>
/// A TLS 1.2 session offered in a ClientHello that offers TLS 1.3 too, as OpenSSL offers one (BL-7291): the server resumes
/// it, refuses it, or takes TLS 1.3.
/// </summary>
[TestClass]
public sealed class TlsClientConnectionTls12ResumptionTests
{
    private static readonly TlsClientSettings Settings = new(Tls13PipeDriver.DefaultSettings with { SendLegacySessionId = true }, Tls12PipeDriver.DefaultSettings);

    [TestMethod]
    [DataRow(true, false)]
    [DataRow(true, true)]
    [DataRow(false, false)]
    public async Task Tls12ServerThatKnowsTheSessionResumesIt(bool byTicket, bool listsAFixedEmptyTicket)
    {
        Tls12TestSessionCache sessions = new();
        Tls12Session session = await ReceiveSessionAsync(sessions, byTicket);
        TlsExtension[] fixedExtensions = listsAFixedEmptyTicket ? [SessionTicketExtension.Encode([])] : [];
        TlsClientSettings settings = Offering(session) with
        {
            Tls13 = Settings.Tls13 with
            {
                FixedExtensions = fixedExtensions,
                ExtensionOrder = [.. Settings.Tls13.ExtensionOrder, .. fixedExtensions.Select(extension => extension.Type)],
            },
        };

        TlsConnectResult result = await ConnectToTls12ServerAsync(settings, new Tls12TestServer(TestServerCredential.Ed25519()) { Sessions = sessions });

        await using Tls12ClientStream stream = result.Tls12Stream!;
        Assert.AreEqual(byTicket, session.Ticket is not null);
        Assert.IsTrue(stream.Handshake.IsResumed);
        CollectionAssert.AreEqual(session.MasterSecret, stream.Handshake.Session!.MasterSecret);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Tls12ServerThatDoesNotKnowTheSessionRunsAFullHandshake(bool byTicket)
    {
        Tls12Session session = await ReceiveSessionAsync(new Tls12TestSessionCache(), byTicket);

        TlsConnectResult result = await ConnectToTls12ServerAsync(Offering(session), new Tls12TestServer(TestServerCredential.Ed25519()));

        await using Tls12ClientStream stream = result.Tls12Stream!;
        Assert.IsFalse(stream.Handshake.IsResumed);
        CollectionAssert.AreNotEqual(session.MasterSecret, stream.Handshake.Session!.MasterSecret);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Tls13ServerRunsAFullTls13Handshake(bool byTicket)
    {
        Tls12Session session = await ReceiveSessionAsync(new Tls12TestSessionCache(), byTicket);
        (Stream clientEnd, Stream serverEnd) = InMemoryPipe.Create();
        Tls13RecordTestServer server = new(serverEnd, new Tls13TestServer(TestServerCredential.Ed25519()));

        Task serverHandshake = server.HandshakeAsync();
        TlsConnectResult result = await ConnectAsync(clientEnd, Offering(session));
        await serverHandshake;

        await using Tls13ClientStream stream = result.Tls13Stream!;
        Assert.IsTrue(stream.Handshake.IsComplete);
        Assert.IsFalse(stream.Handshake.IsResumed);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task SessionIdIsRandomBesideATicketWhateverTheTls13SettingsSend(bool sendsLegacySessionId)
    {
        Tls12Session session = await ReceiveSessionAsync(new Tls12TestSessionCache(), byTicket: true);
        TlsClientSettings settings = Offering(session) with { Tls13 = Settings.Tls13 with { SendLegacySessionId = sendsLegacySessionId } };
        RecordingHelloObserver observer = new();

        await ConnectToTls12ServerAsync(settings with { Tls13 = settings.Tls13 with { HandshakeMessageObserver = observer.Observe } }, new Tls12TestServer(TestServerCredential.Ed25519()));

        ClientHello hello = ClientHello.Decode(observer.ClientHello![HandshakeMessage.HeaderLength..]).Value!;
        Assert.HasCount(32, hello.LegacySessionId);
        CollectionAssert.AreNotEqual(session.SessionId, hello.LegacySessionId);
        CollectionAssert.AreEqual(session.Ticket, hello.Extensions.Single(extension => extension.Type == TlsExtensionType.SessionTicket).Data);
    }

    private static TlsClientSettings Offering(Tls12Session session) => Settings with { Tls12 = Settings.Tls12 with { SessionToResume = session } };

    private static async Task<Tls12Session> ReceiveSessionAsync(Tls12TestSessionCache sessions, bool byTicket)
    {
        TlsConnectResult result = await ConnectToTls12ServerAsync(
            Settings with { Tls12 = Settings.Tls12 with { OfferSessionTicket = byTicket } },
            new Tls12TestServer(TestServerCredential.Ed25519()) { IssueTicket = byTicket, Sessions = sessions });
        await using Tls12ClientStream stream = result.Tls12Stream!;
        return stream.Handshake.Session!;
    }

    private static async Task<TlsConnectResult> ConnectToTls12ServerAsync(TlsClientSettings settings, Tls12TestServer testServer)
    {
        (Stream clientEnd, Stream serverEnd) = InMemoryPipe.Create();
        Task serverHandshake = new Tls12RecordTestServer(serverEnd, testServer).HandshakeAsync();
        TlsConnectResult result = await ConnectAsync(clientEnd, settings);
        await serverHandshake;
        Assert.IsNull(result.Failure);
        return result;
    }

    private static Task<TlsConnectResult> ConnectAsync(Stream clientEnd, TlsClientSettings settings) =>
        TlsClientConnection.ConnectAsync(clientEnd, settings, SystemTlsRandomSource.Instance, new RecordingCertificateVerifier(), CancellationToken.None);

    private sealed class RecordingHelloObserver
    {
        internal byte[]? ClientHello { get; private set; }

        internal void Observe(TlsTrafficDirection direction, TlsContentType contentType, ushort version, ReadOnlySpan<byte> message) => ClientHello ??= message.ToArray();
    }
}
