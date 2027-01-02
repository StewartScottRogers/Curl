using System.Buffers.Binary;
using System.Net.Sockets;
using Curl.Extended.Protocol.DnsQuery.Client;
using Curl.Extended.Protocol.DnsQuery.Transport.Udp;
using Curl.Extended.Protocol.DnsQuery.Wire;
using Curl.Protocol.Abstractions;
using Curl.Quic;
using Curl.Tls;

namespace Curl.Extended.Protocol.DnsQuery.Transport.Quic;

/// <summary>
/// Sends a query over DNS over QUIC (RFC 9250): opens a QUIC connection to the server, port 853 by default, offering
/// only the ALPN token <c>doq</c> (section 4.1.1) and checking the certificate through curl's TLS provider, then sends
/// the query on one client bidirectional stream with DNS Message ID 0 and the two-octet length prefix, ending the
/// stream with FIN (sections 4.2 and 4.2.1). The answer is handed back with the query's own message ID, so the caller
/// matches it as for any transport. An answer whose Message ID is not 0 or that is not exactly one length-prefixed
/// message closes the connection with DOQ_PROTOCOL_ERROR and is exit 8; otherwise the connection closes with
/// DOQ_NO_ERROR (sections 4.3 and 4.5). A server address whose UDP port is closed is passed over for the name's next
/// one, and with none left the transfer ends with exit 7 (EXT-279). A query to UDP port 53 is refused unsent with exit 7 (section 4.1.1, ADR-1233).
/// The handshake keeps to the transfer's TLS options, and nothing is sent when they rule it out (ADR-2057).
/// </summary>
/// <param name="connector">Opens the UDP datagram channel to the server.</param>
/// <param name="tlsProvider">Judges the certificate chain the server presents and says what the TLS options leave the handshake.</param>
internal sealed class DnsQuicTransport(IDatagramConnector connector, ITlsProvider tlsProvider) : IDnsQueryTransport
{
    /// <summary>The ALPN token RFC 9250 section 4.1.1 assigns to DNS over QUIC.</summary>
    public const string ApplicationProtocol = "doq";

    /// <summary>The port RFC 9250 section 4.1.1 assigns to DNS over QUIC.</summary>
    public const int Port = 853;

    /// <summary>The UDP port RFC 9250 section 4.1.1 forbids DNS over QUIC to use: a query to it is refused unsent.</summary>
    public const int ForbiddenPort = 53;

    /// <summary>The message a query to <see cref="ForbiddenPort" /> fails with, exit 7 (ADR-1233).</summary>
    public const string ForbiddenPortMessage = "DNS over QUIC must not use UDP port 53 (RFC 9250 section 4.1.1)";

    /// <summary>DOQ_NO_ERROR (RFC 9250 section 4.3): the connection closes normally.</summary>
    public const long NoError = 0x0;

    /// <summary>DOQ_PROTOCOL_ERROR (RFC 9250 section 4.3): the server broke the DoQ protocol.</summary>
    public const long ProtocolError = 0x2;

    private const int LengthPrefixLength = 2;

    private const int MessageIdLength = 2;

    private const int LargestAnswerLength = LengthPrefixLength + ushort.MaxValue;

    /// <inheritdoc />
    public int DefaultPort => Port;

    /// <summary>Returns the QUIC client settings for <paramref name="host" />: OpenSSL's hello offering only <c>doq</c>.</summary>
    /// <param name="host">The server's host, sent as the TLS server name.</param>
    /// <returns>The settings the QUIC handshake runs with.</returns>
    public static QuicClientSettings CreateQuicSettings(string host) => new()
    {
        Tls = QuicClientSettings.CreateOpenSslTlsSettings(host) with { ApplicationProtocols = [ApplicationProtocol] },
    };

    /// <inheritdoc />
    public async ValueTask<byte[]> ExchangeAsync(string host, int port, byte[] query, ITransferContext context)
    {
        if (port == ForbiddenPort)
        {
            throw new DnsQueryException(CurlExitCode.CouldntConnect, ForbiddenPortMessage);
        }

        (QuicClientConnectionState state, IDatagramChannel channel, DnsQuicCertificateVerifier verifier) = await HandshakeAtAnAddressAsync(host, port, context).ConfigureAwait(false);
        QuicConnection connection = new(state, channel, context.TimeProvider);
        await using (connection.ConfigureAwait(false))
        {
            if (await verifier.RefusalOfChecksAsync(port, context.CancellationToken).ConfigureAwait(false) is { } refusal)
            {
                throw new DnsQueryException(CurlExitCode.PeerFailedVerification, refusal);
            }

            byte[] answer = await AskAsync(connection, query, context.CancellationToken).ConfigureAwait(false);
            query.AsSpan(0, MessageIdLength).CopyTo(answer);
            return answer;
        }
    }

    /// <summary>
    /// Opens the channel and runs the QUIC handshake at the host's first address and, when its port answers with an
    /// ICMP port unreachable, at the next resolved address, as <c>--dns-transport udp</c> does (EXT-279). With no
    /// address left the first refusal ends the transfer, exit 7. Nothing is opened when the TLS options rule the handshake out.
    /// </summary>
    private async ValueTask<(QuicClientConnectionState State, IDatagramChannel Channel, DnsQuicCertificateVerifier Verifier)> HandshakeAtAnAddressAsync(string host, int port, ITransferContext context)
    {
        using OwnHandshakeTerms terms = tlsProvider.TermsOfOwnQuicHandshake();
        if (terms.IsRefused)
        {
            throw new DnsQueryException(terms.ExitCode, terms.ErrorMessage!);
        }

        DatagramOpenResult open = await connector.OpenAsync(host, port, context.CancellationToken).ConfigureAwait(false);
        var walk = new DatagramAddressWalk(open.Resolution);
        SocketException? firstRefusal = null;
        while (true)
        {
            try
            {
                return await HandshakeOverOpenedAsync(host, open, walk, terms, context).ConfigureAwait(false);
            }
            catch (SocketException refused) when (DatagramAddressWalk.IsPortUnreachable(refused))
            {
                firstRefusal ??= refused;
                open = await OpenNextAddressAsync(port, walk, context.CancellationToken).ConfigureAwait(false) is { Channel: not null } reopened
                    ? reopened
                    : throw firstRefusal;
            }
        }
    }

    // Opens the next resolved address that has not refused, by its address literal (the connector's resolution already
    // applied -4, -6 and --resolve), or gives null when none is left.
    private async ValueTask<DatagramOpenResult?> OpenNextAddressAsync(int port, DatagramAddressWalk walk, CancellationToken cancellationToken) =>
        walk.Next() is { } next ? await connector.OpenAsync(next.ToString(), port, cancellationToken).ConfigureAwait(false) : null;

    // Runs the handshake over the channel open gives, connected so that Linux and macOS report a closed port as
    // Windows does rather than let the handshake time out; a refused channel is disposed, recorded in the walk, and
    // the refusal rethrown.
    private async ValueTask<(QuicClientConnectionState State, IDatagramChannel Channel, DnsQuicCertificateVerifier Verifier)> HandshakeOverOpenedAsync(string host, DatagramOpenResult open, DatagramAddressWalk walk, OwnHandshakeTerms terms, ITransferContext context)
    {
        if (open.Channel is not { } channel)
        {
            throw new DnsQueryException(open.ExitCode, open.ErrorMessage!);
        }

        DnsUdpTransport.ConnectToServer(channel);
        DnsQuicCertificateVerifier verifier = new(tlsProvider, host);
        QuicHandshakeUnderTerms handshake = new(terms, host);
        QuicClientConnectionState state = new(handshake.SettingsFrom(CreateQuicSettings(host)), SystemTlsRandomSource.Instance, verifier, context.TimeProvider);
        Exception refusal;
        try
        {
            if (await handshake.RunAsync(state, channel, context.TimeProvider, context.CancellationToken).ConfigureAwait(false) is { } failure)
            {
                throw new DnsQueryException(failure.ExitCode, failure.Message);
            }

            return (state, channel, verifier);
        }
        catch (SocketException refused)
        {
            walk.Refused(channel.ServerEndPoint);
            refusal = refused;
        }
        catch (DnsQueryException failed)
        {
            refusal = failed;
        }

        state.Dispose();
        await channel.DisposeAsync().ConfigureAwait(false);
        throw refusal;
    }

    private static async ValueTask<byte[]> AskAsync(QuicConnection connection, byte[] query, CancellationToken cancellationToken)
    {
        byte[]? answer;
        try
        {
            IMultiplexedStream stream = await connection.OpenBidirectionalStreamAsync(cancellationToken).ConfigureAwait(false);
            await stream.WriteAsync(Framed(query), endStream: true, cancellationToken).ConfigureAwait(false);
            answer = await ReadAnswerAsync(stream, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException exception)
        {
            throw new DnsQueryException(CurlExitCode.RecvError, $"The DNS-over-QUIC server did not answer: {exception.Message}");
        }

        await connection.CloseAsync(answer is null ? ProtocolError : NoError, cancellationToken).ConfigureAwait(false);
        return answer ?? throw new DnsQueryException(CurlExitCode.WeirdServerReply, "The DNS-over-QUIC server's answer was not one length-prefixed message with Message ID 0");
    }

    // The query with Message ID 0 (RFC 9250 section 4.2.1) behind its two-octet length prefix (section 4.2).
    private static byte[] Framed(byte[] query)
    {
        query = DnsEdnsPadding.Pad(query);
        byte[] framed = new byte[LengthPrefixLength + query.Length];
        BinaryPrimitives.WriteUInt16BigEndian(framed, (ushort)query.Length);
        query.AsSpan(MessageIdLength).CopyTo(framed.AsSpan(LengthPrefixLength + MessageIdLength));
        return framed;
    }

    // The answer's DNS message, or null when the stream does not hold exactly one length-prefixed message with
    // Message ID 0 (RFC 9250 sections 4.2, 4.2.1 and 4.3.3). The buffer holds one octet more than the largest framed
    // answer, so an answer that overflows it fails the length check; a read into the full buffer returns no octets.
    private static async ValueTask<byte[]?> ReadAnswerAsync(IMultiplexedStream stream, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[LargestAnswerLength + 1];
        int filled = 0;
        int read;
        while ((read = await stream.ReadAsync(buffer.AsMemory(filled), cancellationToken).ConfigureAwait(false)) > 0)
        {
            filled += read;
        }

        bool framed = filled >= LengthPrefixLength + MessageIdLength
            && BinaryPrimitives.ReadUInt16BigEndian(buffer) == filled - LengthPrefixLength
            && BinaryPrimitives.ReadUInt16BigEndian(buffer.AsSpan(LengthPrefixLength)) == 0;
        return framed ? buffer[LengthPrefixLength..filled] : null;
    }
}
