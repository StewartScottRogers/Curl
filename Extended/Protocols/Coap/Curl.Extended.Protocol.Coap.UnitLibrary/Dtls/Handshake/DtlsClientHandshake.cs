using System.Security.Cryptography;
using Curl.Extended.Protocol.Coap.Client;
using Curl.Extended.Protocol.Coap.Dtls.Record;
using Curl.Extended.Protocol.Coap.Dtls.Retransmission;
using Curl.Extended.Protocol.Coap.Dtls.Wire;
using Curl.Extension.Abstractions.Certificates;
using Curl.Protocol.Abstractions;
using Curl.Tls;
using TlsContentType = Curl.Tls.TlsContentType;

namespace Curl.Extended.Protocol.Coap.Dtls.Handshake;

/// <summary>
/// Runs a DTLS 1.2 client handshake over a datagram channel (RFC 6347 section 4.2, RFC 5246 section
/// 7.3): a ClientHello, again with the cookie of a HelloVerifyRequest; the server's ServerHello,
/// Certificate, ServerKeyExchange, CertificateRequest if it wants the client's certificate, and ServerHelloDone; the chain checked by the transfer's
/// <see cref="ITlsProvider" /> and then by its certificate checks (ADR-1695), and the ECDHE parameters' signature by its
/// leaf; then the <c>--cert</c> certificate if asked for, ClientKeyExchange, CertificateVerify, ChangeCipherSpec and Finished, and the server's Finished checked.
/// The transfer's TLS options say first which cipher suites are offered, or refuse the handshake before anything is sent (ADR-2054). Under
/// <c>--cert-status</c> the ClientHello asks for a stapled OCSP response, which the server sends as CertificateStatus after its Certificate, and
/// a response the terms refuse, or none, fails with exit 91 before the key exchange is sent (ADR-2063). Each
/// flight is resent by <see cref="DtlsFlightRetransmitter" />. A rejected chain fails with the verdict's
/// exit code (60 for an untrusted one), a client certificate that cannot be sent with 58; every other failure, giving up after the retransmissions
/// included, with exit 35.
/// </summary>
internal sealed class DtlsClientHandshake(IDatagramChannel channel, ITlsProvider tlsProvider, string targetHost, int targetPort, TimeProvider timeProvider)
{
    private const int MaximumDatagramLength = 65535;

    private const int RandomLength = 32;

    /// <summary>The AlertLevel of a fatal alert (RFC 5246 section 7.2).</summary>
    private const byte FatalAlertLevel = 2;

    private static readonly HandshakeType[] ServerHelloFlight =
        [HandshakeType.ServerHello, HandshakeType.Certificate, HandshakeType.ServerKeyExchange, HandshakeType.ServerHelloDone];

    private static readonly HandshakeType[] ServerHelloFlightWithCertificateRequest =
        [HandshakeType.ServerHello, HandshakeType.Certificate, HandshakeType.ServerKeyExchange, HandshakeType.CertificateRequest, HandshakeType.ServerHelloDone];

    private readonly DtlsFlightRetransmitter retransmitter = new((datagram, cancellationToken) => channel.SendAsync(datagram, channel.ServerEndPoint, cancellationToken), timeProvider);

    private readonly DtlsHandshakeMessageReader reader = new();

    private readonly List<byte> transcript = [];

    private readonly byte[] clientRandom = RandomNumberGenerator.GetBytes(RandomLength);

    private readonly byte[] buffer = new byte[MaximumDatagramLength];

    private readonly List<byte[]> keyExchangeFragments = [];

    private DtlsRecordOpener openRecord = OpenEpochZeroRecord;

    private ulong epochZeroSequenceNumber;

    private ushort nextMessageSequence;

    private ushort cipherSuite;

    private delegate bool DtlsRecordOpener(ReadOnlySpan<byte> record, out DtlsRecordHeader header, out byte[] plaintext);

    /// <summary>Runs the handshake.</summary>
    /// <returns>The session that protects application data under the negotiated keys.</returns>
    /// <exception cref="CoapException">The handshake failed; <see cref="CoapException.ExitCode" /> says why.</exception>
    public async ValueTask<DtlsClientSession> RunAsync(CancellationToken cancellationToken)
    {
        using OwnHandshakeTerms terms = tlsProvider.TermsOfOwnTls12Handshake(DtlsClientHello.CipherSuites);
        if (terms.IsRefused)
        {
            throw new CoapException(terms.ExitCode, terms.ErrorMessage!);
        }

        DtlsOffer offer = DtlsOffer.Under(terms);
        try
        {
            List<DtlsHandshakeMessage> serverFlight = await ExchangeHellosAsync(terms, offer, cancellationToken).ConfigureAwait(false);
            return await ExchangeKeysAsync(serverFlight, terms, offer, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException exception)
        {
            throw new CoapException(CurlExitCode.SslConnectError, exception.Message);
        }
        catch (FormatException exception)
        {
            throw new CoapException(CurlExitCode.SslConnectError, $"DTLS handshake message does not parse: {exception.Message}");
        }
    }

    private static bool OpenEpochZeroRecord(ReadOnlySpan<byte> record, out DtlsRecordHeader header, out byte[] plaintext)
    {
        header = DtlsRecordHeader.Decode(record);
        plaintext = record[DtlsRecordHeader.HeaderLength..].ToArray();
        return header.Epoch == 0;
    }

    private static void Require(bool condition, string failure)
    {
        if (!condition)
        {
            throw new CoapException(CurlExitCode.SslConnectError, $"DTLS handshake failed: {failure}");
        }
    }

    private static T Decoded<T>(TlsDecodeResult<T> result, HandshakeType messageType)
    {
        Require(result.Succeeded, $"the server's {messageType} does not parse");
        return result.Value;
    }

    /// <summary>Sends the ClientHello, again with each HelloVerifyRequest's cookie, until the server answers with its hello flight (RFC 6347 section 4.2.1).</summary>
    private async ValueTask<List<DtlsHandshakeMessage>> ExchangeHellosAsync(OwnHandshakeTerms terms, DtlsOffer offer, CancellationToken cancellationToken)
    {
        byte[] cookie = [];
        for (int verifyRequests = 0; ; verifyRequests++)
        {
            DtlsHandshakeMessage hello = new(HandshakeType.ClientHello, nextMessageSequence++, DtlsClientHello.Encode(clientRandom, cookie, targetHost, offer.CipherSuites, terms.RefusalOfStapledStatus is not null, offer.SignatureSchemes));
            List<DtlsHandshakeMessage> flight = await SendFlightAsync(
                () => [Epoch0Record(TlsContentType.Handshake, hello.TranscriptBytes())],
                type => type is DtlsHelloVerifyRequest.MessageType or HandshakeType.ServerHelloDone,
                cancellationToken).ConfigureAwait(false);
            if (flight[^1].MessageType != DtlsHelloVerifyRequest.MessageType)
            {
                // The transcript starts at the ClientHello the server answered: section 4.2.6 leaves out the first and the HelloVerifyRequest.
                transcript.AddRange(hello.TranscriptBytes());
                return flight;
            }

            Require(verifyRequests == 0, "the server sent a second HelloVerifyRequest");
            cookie = DtlsHelloVerifyRequest.Decode(flight[^1].Body).Cookie;
        }
    }

    /// <summary>Checks the server's hello flight, then sends the key exchange and Finished and checks the server's Finished (RFC 5246 sections 7.4.1.3 to 7.4.9).</summary>
    private async ValueTask<DtlsClientSession> ExchangeKeysAsync(List<DtlsHandshakeMessage> serverFlight, OwnHandshakeTerms terms, DtlsOffer offer, CancellationToken cancellationToken)
    {
        Tls12CertificateRequest? certificateRequest = TakeServerFlight(serverFlight, terms.RefusalOfStapledStatus is not null, out byte[]? stapledStatus);
        ServerHello hello = Decoded(ServerHello.Decode(serverFlight[0].Body), HandshakeType.ServerHello);
        Require(hello.LegacyVersion == DtlsRecordHeader.Dtls12Version, "the server did not choose DTLS 1.2");
        Require(offer.CipherSuites.Contains(hello.CipherSuite), $"the server chose cipher suite 0x{hello.CipherSuite:X4}, which the client did not offer");
        cipherSuite = hello.CipherSuite;
        Tls12CertificateMessage certificate = Decoded(Tls12CertificateMessage.Decode(serverFlight[1].Body), HandshakeType.Certificate);
        byte[] leaf = await VerifyCertificateChainAsync(certificate, cancellationToken).ConfigureAwait(false);
        RequireAcceptedStatus(terms, certificate, stapledStatus);
        Tls12ServerKeyExchange keyExchange = Decoded(Tls12ServerKeyExchange.Decode(serverFlight[2].Body, Tls12KeyExchange.Ecdhe, true, true), HandshakeType.ServerKeyExchange);
        Tls12EcdheParameters parameters = (Tls12EcdheParameters)keyExchange.Parameters;
        Require(parameters.NamedGroup == TlsNamedGroup.Secp256r1, $"the server chose group 0x{parameters.NamedGroup:X4}, which the client did not offer");
        Require(offer.SignatureSchemes.Contains(keyExchange.SignatureAlgorithm!.Value), $"the server signed with scheme 0x{keyExchange.SignatureAlgorithm.Value:X4}, which the client did not offer");
        DtlsClientAuthentication? authentication = certificateRequest is null ? null : DtlsClientAuthentication.AnswerTo(certificateRequest, terms);
        using EcdhKeyShare clientShare = EcdhKeyShare.Generate(TlsNamedGroup.Secp256r1);
        byte[]? preMasterSecret = clientShare.ComputeSharedSecret(parameters.PublicKey);
        Require(preMasterSecret is not null, "the server's ECDHE public value is not a point on secp256r1");
        Require(
            DtlsServerKeyExchangeSignature.Verify(leaf, keyExchange.SignatureAlgorithm!.Value, keyExchange.BuildSignedContent(clientRandom, hello.Random), keyExchange.Signature!),
            "the server's ServerKeyExchange signature does not verify with its certificate's key");
        AddToKeyExchangeFlight(HandshakeType.Certificate, authentication?.CertificateBody);
        AddToKeyExchangeFlight(HandshakeType.ClientKeyExchange, new Tls12ClientKeyExchange(Tls12KeyExchange.Ecdhe, clientShare.PublicKey).Encode()[HandshakeMessage.HeaderLength..]);
        byte[] masterSecret = MasterSecretFrom(preMasterSecret!, hello);
        AddToKeyExchangeFlight(HandshakeType.CertificateVerify, authentication?.CertificateVerifyBodyOver([.. transcript]));
        Tls12BulkCipher bulkCipher = hello.CipherSuite == DtlsClientHello.EcdheEcdsaWithAes128Ccm8 ? Tls12BulkCipher.Aes128Ccm8 : Tls12BulkCipher.Aes128Gcm;
        return await FinishAsync(masterSecret, DtlsKeyBlock.Derive(masterSecret, clientRandom, hello.Random, bulkCipher), bulkCipher, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Takes the CertificateStatus out of the server's hello flight, where it follows the Certificate (RFC 6066 section 8).
    /// One that was not asked for is left, and fails the flight's order.
    /// </summary>
    /// <returns>The DER OCSP response, or <see langword="null" /> when the server stapled none.</returns>
    private byte[]? TakeStapledStatus(List<DtlsHandshakeMessage> serverFlight, bool wasAskedFor)
    {
        if (!wasAskedFor || serverFlight.Count < 3 || serverFlight[2].MessageType != HandshakeType.CertificateStatus)
        {
            return null;
        }

        DtlsHandshakeMessage status = serverFlight[2];
        serverFlight.RemoveAt(2);
        return Decoded(StatusRequestExtension.DecodeOcspResponse(status.Body), HandshakeType.CertificateStatus);
    }

    private void RequireAcceptedStatus(OwnHandshakeTerms terms, Tls12CertificateMessage certificate, byte[]? stapledStatus)
    {
        if (terms.RefusalOfStapledStatus?.Invoke(certificate.CertificateList, targetHost, stapledStatus) is { } refusal)
        {
            throw new CoapException(CurlExitCode.SslInvalidCertStatus, refusal);
        }
    }

    /// <summary>Adds the server's hello flight to the transcript, takes its stapled OCSP response and checks the order of the rest.</summary>
    /// <returns>The server's CertificateRequest, or <see langword="null" /> when it sent none.</returns>
    private Tls12CertificateRequest? TakeServerFlight(List<DtlsHandshakeMessage> serverFlight, bool askedForStatus, out byte[]? stapledStatus)
    {
        foreach (DtlsHandshakeMessage message in serverFlight)
        {
            transcript.AddRange(message.TranscriptBytes());
        }

        stapledStatus = TakeStapledStatus(serverFlight, askedForStatus);
        bool asksForCertificate = serverFlight.Count == ServerHelloFlightWithCertificateRequest.Length;
        Require(
            serverFlight.Select(message => message.MessageType).SequenceEqual(asksForCertificate ? ServerHelloFlightWithCertificateRequest : ServerHelloFlight),
            "the server's hello flight is not ServerHello, Certificate, ServerKeyExchange, an optional CertificateRequest and ServerHelloDone");

        return asksForCertificate
            ? Decoded(Tls12CertificateRequest.Decode(serverFlight[3].Body, hasSignatureAlgorithms: true), HandshakeType.CertificateRequest)
            : null;
    }

    /// <summary>Derives the master secret; under extended_master_secret its session hash covers the transcript through ClientKeyExchange (RFC 7627 section 4).</summary>
    private byte[] MasterSecretFrom(byte[] preMasterSecret, ServerHello hello) =>
        hello.Extensions.Any(extension => extension.Type == TlsExtensionType.ExtendedMasterSecret)
            ? TlsPrf.Sha256.ComputeExtendedMasterSecret(preMasterSecret, SHA256.HashData([.. transcript]))
            : TlsPrf.Sha256.ComputeMasterSecret(preMasterSecret, clientRandom, hello.Random);

    /// <summary>Adds a message, unless its body is <see langword="null" />, to the client's second flight and to the transcript.</summary>
    private void AddToKeyExchangeFlight(HandshakeType messageType, byte[]? body)
    {
        if (body is null)
        {
            return;
        }

        DtlsHandshakeMessage message = new(messageType, nextMessageSequence++, body);
        transcript.AddRange(message.TranscriptBytes());
        keyExchangeFragments.AddRange(message.FragmentsToSend());
    }

    private async ValueTask<byte[]> VerifyCertificateChainAsync(Tls12CertificateMessage certificate, CancellationToken cancellationToken)
    {
        Require(certificate.CertificateList.Count > 0, "the server sent no certificate");
        ReadOnlyMemory<byte>[] chain = [.. certificate.CertificateList.Select(der => (ReadOnlyMemory<byte>)der)];
        ServerCertificateChainVerdict verdict = tlsProvider.VerifyChainBeforeChecks(chain, targetHost);
        if (!verdict.IsAccepted)
        {
            throw new CoapException(verdict.ExitCode, verdict.ErrorMessage!);
        }

        if (await tlsProvider.RefusalOfChecksAsync(chain, targetHost, targetPort, ServerTransport.Udp, cancellationToken).ConfigureAwait(false) is { } refusal)
        {
            throw new CoapException(CurlExitCode.PeerFailedVerification, refusal);
        }

        return certificate.CertificateList[0];
    }

    /// <summary>Sends the key exchange messages, ChangeCipherSpec and the protected Finished, and checks the server's Finished (RFC 5246 section 7.4.9).</summary>
    private async ValueTask<DtlsClientSession> FinishAsync(byte[] masterSecret, Tls12KeyBlock keys, Tls12BulkCipher bulkCipher, CancellationToken cancellationToken)
    {
        DtlsRecordProtector protector = new(keys.ClientWrite, 1, bulkCipher);
        DtlsRecordUnprotector unprotector = new(keys.ServerWrite, 1, bulkCipher);
        DtlsClientSession session = new(channel, protector, unprotector) { CipherSuite = cipherSuite };
        try
        {
            openRecord = unprotector.TryUnprotect;
            byte[] verifyData = TlsPrf.Sha256.ComputeClientVerifyData(masterSecret, SHA256.HashData([.. transcript]));
            byte[] finishedFragment = new DtlsHandshakeMessage(HandshakeType.Finished, nextMessageSequence++, verifyData).TranscriptBytes();
            transcript.AddRange(finishedFragment);
            List<DtlsHandshakeMessage> flight = await SendFlightAsync(
                () => [.. keyExchangeFragments.Select(fragment => (ReadOnlyMemory<byte>)Epoch0Record(TlsContentType.Handshake, fragment)), Epoch0Record(TlsContentType.ChangeCipherSpec, [1]), protector.Protect(TlsContentType.Handshake, finishedFragment)],
                type => type == HandshakeType.Finished,
                cancellationToken).ConfigureAwait(false);
            byte[] expected = TlsPrf.Sha256.ComputeServerVerifyData(masterSecret, SHA256.HashData([.. transcript]));
            Require(CryptographicOperations.FixedTimeEquals(flight[^1].Body, expected), "the server's Finished does not match the handshake");
            return session;
        }
        catch
        {
            session.Dispose();
            throw;
        }
    }

    private async ValueTask<List<DtlsHandshakeMessage>> SendFlightAsync(Func<IReadOnlyList<ReadOnlyMemory<byte>>> sealFlight, Func<HandshakeType, bool> endsServerFlight, CancellationToken cancellationToken) =>
        await retransmitter.SendFlightAsync(sealFlight, stop => ReadServerFlightAsync(endsServerFlight, stop), cancellationToken).ConfigureAwait(false);

    /// <summary>Reads datagrams until the server's flight ends with a message <paramref name="endsServerFlight" /> accepts.</summary>
    private async Task<List<DtlsHandshakeMessage>> ReadServerFlightAsync(Func<HandshakeType, bool> endsServerFlight, CancellationToken cancellationToken)
    {
        List<DtlsHandshakeMessage> flight = [];
        while (true)
        {
            DatagramReceived datagram = await channel.ReceiveAsync(buffer, cancellationToken).ConfigureAwait(false);
            AddHandshakeFragments(buffer.AsSpan(0, datagram.Length));
            while (reader.TryTakeNext(out DtlsHandshakeMessage message))
            {
                flight.Add(message);
                if (endsServerFlight(message.MessageType))
                {
                    return flight;
                }
            }
        }
    }

    private void AddHandshakeFragments(ReadOnlySpan<byte> datagram)
    {
        foreach (byte[] record in DtlsDatagramRecords.Split(datagram))
        {
            if (!openRecord(record, out DtlsRecordHeader header, out byte[] plaintext))
            {
                continue;
            }

            if (header.ContentType == TlsContentType.Handshake)
            {
                DtlsDatagramRecords.HandshakeFragmentsOf(plaintext).ForEach(reader.Add);
            }
            else if (header.ContentType == TlsContentType.Alert)
            {
                EndOnFatalAlert(plaintext);
            }
        }
    }

    /// <summary>Ends the handshake when the server sent a fatal alert (RFC 6347 section 4.2.7, RFC 5246 section 7.2); a warning alert, or one too short to read, is ignored.</summary>
    private static void EndOnFatalAlert(byte[] alert)
    {
        if (alert is [FatalAlertLevel, byte description, ..])
        {
            throw new CoapException(CurlExitCode.SslConnectError, $"DTLS handshake failed: the server sent the fatal alert {(TlsAlertDescription)description}");
        }
    }

    private byte[] Epoch0Record(TlsContentType contentType, byte[] fragment) =>
        [.. new DtlsRecordHeader(contentType, DtlsRecordHeader.Dtls12Version, 0, epochZeroSequenceNumber++, (ushort)fragment.Length).Encode(), .. fragment];
}
