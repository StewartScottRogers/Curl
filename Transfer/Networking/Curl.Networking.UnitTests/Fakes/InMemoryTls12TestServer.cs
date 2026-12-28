using System.Buffers.Binary;
using System.Security.Cryptography;

using Curl.Networking.Fakes.Tls13Server;
using Curl.Tls;

namespace Curl.Networking.Fakes;

/// <summary>
/// The server end of TLS 1.2 handshakes that resumes the sessions it gave earlier, by ticket or by session ID, on every platform
/// alike, which <see cref="System.Net.Security.SslStream" /> does not. It speaks ECDHE_ECDSA_WITH_AES_128_GCM_SHA256 or
/// ECDHE_RSA_WITH_AES_128_GCM_SHA256, whichever its certificate's key calls for: a small part of <c>Curl.Tls.UnitTests</c>' <c>Tls12TestServer</c>, which uses that library's internals.
/// It sends its issuer certificates as given. <see cref="System.Net.Security.SslStream" /> as a server cannot on Windows without
/// adding them to the certificate store of the user (BL-7521), so no test gives it any.
/// </summary>
/// <param name="credential">The server's certificate and key, ECDSA P-256 or RSA.</param>
internal sealed class InMemoryTls12TestServer(TestServerCredential credential)
{
    private const ushort CipherSuite = 0xc02b;

    private const ushort RsaCipherSuite = 0xc02f;

    /// <summary>A TLS 1.2 alert record: level fatal (2), description handshake_failure (40).</summary>
    private static readonly byte[] HandshakeFailureAlert = [0x15, 0x03, 0x03, 0x00, 0x02, 0x02, 0x28];

    private static readonly Tls12CipherSuite Suite = Tls12CipherSuite.Find(CipherSuite)!;

    private readonly Dictionary<string, byte[]> _masterSecrets = [];

    /// <summary>Whether the ServerHello carries <c>renegotiation_info</c>; a legacy server's does not.</summary>
    public bool SendsRenegotiationInfo { get; init; } = true;

    /// <summary>Gets the DER certificates sent after the leaf, issuer first.</summary>
    public IReadOnlyList<byte[]> IssuerCertificates { get; init; } = [];

    /// <summary>Gets the ECDHE group; a test whose client is <see cref="System.Net.Security.SslStream" /> names secp256r1, which every platform's has.</summary>
    public ushort Group { get; init; } = TlsNamedGroup.X25519;

    /// <summary>Gets a value indicating whether <see cref="RefuseForWantOfAClientCertificateAsync" /> sent its alert.</summary>
    public bool AlertSent { get; private set; }

    private ushort OfferedCipherSuite => credential.SigningKey is EcdsaTlsSigningKey ? CipherSuite : RsaCipherSuite;

    /// <summary>
    /// Sends the first flight with a CertificateRequest and then a fatal handshake_failure alert, as
    /// <c>openssl s_server -Verify 1</c> ends a handshake with a client that has no certificate. A .NET server cannot
    /// stand in for that: it lets the client finish the handshake and refuses the missing certificate only afterwards.
    /// </summary>
    /// <param name="transport">The server's end of the connection, closed after the alert.</param>
    public async Task RefuseForWantOfAClientCertificateAsync(Stream transport)
    {
        var handshake = new Handshake(transport);
        ClientHello hello = await ReceiveClientHelloAsync(handshake);
        byte[] serverRandom = RandomNumberGenerator.GetBytes(32);
        await handshake.SendAsync(ServerHelloMessage(serverRandom, RandomNumberGenerator.GetBytes(32), givesTicket: false));
        await SendCertificateAndKeyShareAsync(handshake, hello, serverRandom);
        ushort[] schemes = [TlsSignatureScheme.EcdsaSecp256r1Sha256, TlsSignatureScheme.RsaPssRsaeSha256, TlsSignatureScheme.RsaPkcs1Sha256];
        await handshake.SendAsync(new Tls12CertificateRequest([1, 64], schemes, []).Encode());
        await handshake.SendAsync(new HandshakeMessage(HandshakeType.ServerHelloDone, []).Encode());
        await transport.WriteAsync(HandshakeFailureAlert);
        AlertSent = true;
        await transport.DisposeAsync();
    }

    /// <summary>Handshakes once with the client on <paramref name="transport" />.</summary>
    /// <param name="transport">The server's end of the connection.</param>
    /// <returns>Whether the handshake resumed the session the client offered.</returns>
    public async Task<bool> HandshakeAsync(Stream transport)
    {
        var handshake = new Handshake(transport);
        ClientHello hello = await ReceiveClientHelloAsync(handshake);
        byte[] serverRandom = RandomNumberGenerator.GetBytes(32);
        byte[]? masterSecret = _masterSecrets.GetValueOrDefault(Convert.ToHexString(OfferedSession(hello)));
        bool isResumed = masterSecret is not null;
        byte[] sessionId = isResumed ? hello.LegacySessionId : RandomNumberGenerator.GetBytes(32);
        // A client that takes tickets gets one with each handshake, and can resume by it alone.
        bool givesTicket = hello.Extensions.Any(extension => extension.Type == TlsExtensionType.SessionTicket);
        await handshake.SendAsync(ServerHelloMessage(serverRandom, sessionId, givesTicket));
        if (masterSecret is null)
        {
            masterSecret = await ExchangeKeysAsync(handshake, hello, serverRandom);
            if (!givesTicket)
            {
                _masterSecrets[Convert.ToHexString(sessionId)] = masterSecret;
            }
        }

        handshake.DeriveKeys(masterSecret, hello.Random, serverRandom);
        if (!isResumed)
        {
            await handshake.ReceiveFinishedAsync(masterSecret);
        }

        if (givesTicket)
        {
            byte[] ticket = RandomNumberGenerator.GetBytes(16);
            _masterSecrets[Convert.ToHexString(ticket)] = masterSecret;
            await handshake.SendAsync(new Tls12NewSessionTicket(7200, ticket).Encode());
        }

        await handshake.SendFinishedAsync(masterSecret);
        if (isResumed)
        {
            await handshake.ReceiveFinishedAsync(masterSecret);
        }

        return isResumed;
    }

    private static async Task<ClientHello> ReceiveClientHelloAsync(Handshake handshake)
    {
        byte[] helloMessage = await handshake.ReceiveAsync();
        return ClientHello.Decode(helloMessage[HandshakeMessage.HeaderLength..]).Value!;
    }

    private byte[] ServerHelloMessage(byte[] serverRandom, byte[] sessionId, bool givesTicket) =>
        new ServerHello((ushort)TlsProtocolVersion.Tls12, serverRandom, sessionId, OfferedCipherSuite, 0, [.. ServerHelloExtensions(givesTicket).Where(extension => SendsRenegotiationInfo || extension.Type != TlsExtensionType.RenegotiationInfo)]).Encode();

    private static byte[] OfferedSession(ClientHello hello) =>
        hello.Extensions.FirstOrDefault(extension => extension.Type == TlsExtensionType.SessionTicket) is { Data.Length: > 0 } ticket ? ticket.Data : hello.LegacySessionId;

    private static TlsExtension[] ServerHelloExtensions(bool givesTicket)
    {
        TlsExtension[] always = [RenegotiationInfoExtension.Encode([]), new TlsExtension(TlsExtensionType.ExtendedMasterSecret, [])];
        return givesTicket ? [.. always, new TlsExtension(TlsExtensionType.SessionTicket, [])] : always;
    }

    private async Task<byte[]> ExchangeKeysAsync(Handshake handshake, ClientHello hello, byte[] serverRandom)
    {
        Tls13KeyShare share = await SendCertificateAndKeyShareAsync(handshake, hello, serverRandom);
        await handshake.SendAsync(new HandshakeMessage(HandshakeType.ServerHelloDone, []).Encode());
        byte[] clientKeyExchange = await handshake.ReceiveAsync();
        byte[] clientPublicKey = Tls12ClientKeyExchange.Decode(clientKeyExchange[HandshakeMessage.HeaderLength..], Suite.KeyExchange).Value!.ExchangeKeys;
        return Suite.PrfFor(TlsProtocolVersion.Tls12).ComputeExtendedMasterSecret(share.ComputeSharedSecret(clientPublicKey)!, handshake.TranscriptHash);
    }

    private async Task<Tls13KeyShare> SendCertificateAndKeyShareAsync(Handshake handshake, ClientHello hello, byte[] serverRandom)
    {
        Tls13KeyShare share = SystemTlsRandomSource.Instance.CreateKeyShare(Group);
        Tls12EcdheParameters parameters = new(Group, share.PublicKey);
        byte[] signature = credential.SigningKey.Sign(credential.Scheme, [.. hello.Random, .. serverRandom, .. parameters.Encode()]);
        await handshake.SendAsync(new Tls12CertificateMessage([credential.Certificate, .. IssuerCertificates]).Encode());
        await handshake.SendAsync(new Tls12ServerKeyExchange(parameters, credential.Scheme, signature).Encode());
        return share;
    }

    // One handshake's transcript and record states; each message is one record.
    private sealed class Handshake(Stream transport)
    {
        private readonly List<byte> _transcript = [];
        private Tls12RecordReadState _reader = Tls12RecordReadState.CreatePlaintext(TlsProtocolVersion.Tls12);
        private Tls12RecordWriteState _writer = Tls12RecordWriteState.CreatePlaintext(TlsProtocolVersion.Tls12);
        private Tls12RecordProtectionParameters _protection = null!;
        private Tls12KeyBlock _keys = null!;

        internal byte[] TranscriptHash => SHA256.HashData([.. _transcript]);

        internal async Task<byte[]> ReceiveAsync()
        {
            byte[] message = await ReceiveRecordAsync();
            _transcript.AddRange(message);
            return message;
        }

        internal async Task SendAsync(byte[] message)
        {
            _transcript.AddRange(message);
            await SendRecordAsync(TlsContentType.Handshake, message);
        }

        internal void DeriveKeys(byte[] masterSecret, byte[] clientRandom, byte[] serverRandom)
        {
            _protection = Suite.RecordProtectionFor(TlsProtocolVersion.Tls12, false);
            _keys = Tls12KeyBlock.Partition(_protection, Prf.ComputeKeyBlock(masterSecret, serverRandom, clientRandom, _protection.KeyBlockLength));
        }

        internal async Task SendFinishedAsync(byte[] masterSecret)
        {
            await SendRecordAsync(TlsContentType.ChangeCipherSpec, [1]);
            _writer = Tls12RecordWriteState.Create(_protection, _keys.ServerWrite, SystemTlsRandomSource.Instance);
            await SendAsync(new Finished(Prf.ComputeServerVerifyData(masterSecret, TranscriptHash)).Encode());
        }

        internal async Task ReceiveFinishedAsync(byte[] masterSecret)
        {
            CollectionAssert.AreEqual(new byte[] { 1 }, await ReceiveRecordAsync());
            _reader = Tls12RecordReadState.Create(_protection, _keys.ClientWrite);
            byte[] expected = Prf.ComputeClientVerifyData(masterSecret, TranscriptHash);
            CollectionAssert.AreEqual(expected, (await ReceiveAsync())[HandshakeMessage.HeaderLength..]);
        }

        private static TlsPrf Prf => Suite.PrfFor(TlsProtocolVersion.Tls12);

        private async Task<byte[]> ReceiveRecordAsync()
        {
            byte[] header = new byte[5];
            await transport.ReadExactlyAsync(header);
            byte[] fragment = new byte[BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(3))];
            await transport.ReadExactlyAsync(fragment);
            return _reader.Unprotect((TlsContentType)header[0], fragment).Value!;
        }

        private async Task SendRecordAsync(TlsContentType type, byte[] content)
        {
            await transport.WriteAsync(_writer.Protect(type, content));
            await transport.FlushAsync();
        }
    }
}
