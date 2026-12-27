using System.Security.Cryptography.X509Certificates;
using Curl.Conformance.Extended.Harness;
using Curl.Conformance.Extended.Mqtt5.Transports;

namespace Curl.Conformance.Extended.Syslog;

/// <summary>
/// A syslog collector written from the RFCs: one datagram a message over UDP (RFC 5426), and octet-counted frames over
/// TCP (RFC 6587) or, with a certificate, over TLS (RFC 5425). On a TLS case give it a plain TCP route: it runs the
/// handshake itself, so a certificate curl refuses is recorded instead of failing the run. Everything it receives is
/// checked, and what is malformed is recorded as refused.
/// </summary>
/// <param name="certificate">The TLS certificate with its private key, or <see langword="null"/> for clear text.</param>
public sealed class SyslogReferenceReceiver(X509Certificate2? certificate = null) : IReferenceServer, IDatagramReferenceServer
{
    private readonly List<byte[]> messages = [];

    private readonly List<string> refusals = [];

    /// <summary>Gets each accepted message's octets, without framing.</summary>
    public IReadOnlyList<byte[]> Messages => messages;

    /// <summary>Gets why each datagram, message or stream was refused.</summary>
    public IReadOnlyList<string> Refusals => refusals;

    /// <summary>Gets the octets a connection carried, decrypted on TLS.</summary>
    public byte[] StreamReceived { get; private set; } = [];

    /// <summary>Gets why a connection ended other than by the end of its stream, such as a refused handshake.</summary>
    public string? ConnectionFailure { get; private set; }

    /// <inheritdoc />
    public IReadOnlyList<ReadOnlyMemory<byte>> Answer(ReadOnlyMemory<byte> datagram)
    {
        Accept(datagram.ToArray());
        return [];
    }

    /// <inheritdoc />
    public async Task ServeAsync(ReferenceConnection connection, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connection);
        using MemoryStream received = new();
        try
        {
            await using Stream wire = await OpenAsync(connection, cancellationToken).ConfigureAwait(false);
            await wire.CopyToAsync(received, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            ConnectionFailure = failure.GetBaseException().Message;
        }

        StreamReceived = received.ToArray();
        AcceptFrames(StreamReceived);
    }

    private async Task<Stream> OpenAsync(ReferenceConnection connection, CancellationToken cancellationToken)
    {
        DelegatingDuplexStream clear = new(connection.ReadAsync, connection.WriteAsync);
        return certificate is null
            ? clear
            : await TlsServerStream.AcceptAsync(clear, new TlsServerOptions(certificate, [], RequestClientCertificate: false), TlsServerStream.PlatformServesTls13, cancellationToken)
                .ConfigureAwait(false);
    }

    private void AcceptFrames(byte[] stream)
    {
        try
        {
            foreach (byte[] message in SyslogReferenceOctetCounting.Split(stream))
            {
                Accept(message);
            }
        }
        catch (FormatException refusal)
        {
            refusals.Add(refusal.Message);
        }
    }

    private void Accept(byte[] message)
    {
        try
        {
            SyslogReferenceMessage.Parse(message);
            messages.Add(message);
        }
        catch (FormatException refusal)
        {
            refusals.Add(refusal.Message);
        }
    }
}
