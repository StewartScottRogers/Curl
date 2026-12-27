using System.Runtime.InteropServices;

namespace Curl.Tls;

/// <summary>
/// A connected TLS 1.3 client, read and written like the stream <c>SslStream</c> gives:
/// writes go out as protected application data records of at most 2^14 bytes, reads
/// return application data. Post-handshake messages are handled as they arrive: a
/// NewSessionTicket goes to the handshake (<see cref="Handshake" />), a CertificateRequest
/// (once <c>post_handshake_auth</c> was offered) is answered with the handshake's
/// Certificate, CertificateVerify and Finished, and a KeyUpdate moves the read keys on and,
/// when the server asks, is answered before the next write, which goes out under the client's next keys.
/// <c>close_notify</c> ends the stream, and so does the transport ending without one, as
/// with <c>SslStream</c>: <see cref="CloseNotifyReceived" /> tells the two apart, so the
/// caller can fail an unfinished transfer with curl's exit 56 (ADR-0157). Any
/// other alert, or a record that fails its checks, fails the stream with a
/// <see cref="TlsAlertException" />, the alert sent to the server first when the client
/// raised it. The stream is asynchronous only: the synchronous <c>Read</c> and
/// <c>Write</c> throw <see cref="NotSupportedException" />.
/// </summary>
public sealed class Tls13ClientStream : Stream
{
    private readonly Stream transport;
    private readonly Tls13RecordLayer layer;
    private readonly List<byte> postHandshakeBytes = [];
    private readonly RecordAnswer answer = new();
    private byte[] pending = [];
    private int pendingOffset;
    private bool endOfStream;
    private bool shutdownSent;
    private bool disposed;
    private TlsAlertException? failure;

    internal Tls13ClientStream(Stream transport, Tls13RecordLayer layer, Tls13ClientHandshake handshake)
    {
        this.transport = transport;
        this.layer = layer;
        Handshake = handshake;
    }

    /// <summary>Gets the completed handshake: the negotiated suite, group, ALPN protocol, server certificates and the tickets received so far.</summary>
    public Tls13ClientHandshake Handshake { get; }

    /// <summary>Gets a value indicating whether the stream ended with the server's <c>close_notify</c>, rather than with the transport ending.</summary>
    public bool CloseNotifyReceived { get; private set; }

    /// <inheritdoc />
    public override bool CanRead => !disposed;

    /// <inheritdoc />
    public override bool CanWrite => !disposed;

    /// <inheritdoc />
    public override bool CanSeek => false;

    /// <inheritdoc />
    public override long Length => throw new NotSupportedException("A TLS stream has no length.");

    /// <inheritdoc />
    public override long Position
    {
        get => throw new NotSupportedException("A TLS stream has no position.");
        set => throw new NotSupportedException("A TLS stream has no position.");
    }

    /// <inheritdoc />
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        ThrowIfUnusable();
        if (buffer.IsEmpty)
        {
            return 0;
        }

        while (NeedsRecord)
        {
            await ReceiveRecordAsync(cancellationToken).ConfigureAwait(false);
        }

        int count = Math.Min(buffer.Length, pending.Length - pendingOffset);
        pending.AsMemory(pendingOffset, count).CopyTo(buffer);
        pendingOffset += count;
        return count;
    }

    /// <summary>
    /// Takes in the next record when the plaintext of the last one is all read, so a <c>close_notify</c>
    /// already received from the transport is known before the next read (STD-343). The next read returns
    /// what the record carried; a failure it raised is thrown by that read, not here.
    /// </summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>A task that completes when the record is taken in or there was nothing to take.</returns>
    public async Task ReadAheadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            ThrowIfUnusable();
            if (NeedsRecord)
            {
                await ReceiveRecordAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (TlsAlertException)
        {
            // failure is kept, and the next read throws it.
        }
    }

    /// <inheritdoc />
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    /// <inheritdoc />
    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        ThrowIfUnusable();
        if (shutdownSent)
        {
            throw new InvalidOperationException("The stream has sent close_notify and can write no more.");
        }

        if (!buffer.IsEmpty)
        {
            await layer.SendAsync(TlsEncryptionLevel.Application, TlsContentType.ApplicationData, buffer, Tls13RecordProtection.LegacyRecordVersion, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    /// <summary>Sends a KeyUpdate and moves the client's write keys on (RFC 8446 section 4.6.3).</summary>
    /// <param name="requestServerUpdate">Whether to ask the server to move its keys on too.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the KeyUpdate is sent.</returns>
    public Task UpdateKeysAsync(bool requestServerUpdate, CancellationToken cancellationToken = default)
    {
        ThrowIfUnusable();
        return layer.SendKeyUpdateAsync(requestServerUpdate, cancellationToken);
    }

    /// <summary>Sends <c>close_notify</c> once; the stream can still read what the server sends after it.</summary>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the alert is sent.</returns>
    public async Task ShutdownAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfUnusable();
        if (!shutdownSent)
        {
            shutdownSent = true;
            await layer.SendAlertAsync(TlsAlertDescription.CloseNotify, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Does nothing: every write has flushed the transport before it returns.</summary>
    /// <param name="cancellationToken">Not used.</param>
    /// <returns>A completed task.</returns>
    public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public override void Flush() => transport.Flush();

    /// <summary>Not supported: the stream is asynchronous only.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException("Read a TLS stream with ReadAsync.");

    /// <summary>Not supported: the stream is asynchronous only.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException("Write a TLS stream with WriteAsync.");

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException("A TLS stream cannot seek.");

    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException("A TLS stream has no length.");

    /// <summary>Disposes the transport and zeroes the keys, without sending <c>close_notify</c> (<see cref="ShutdownAsync" /> sends it).</summary>
    /// <param name="disposing">Whether the call comes from <see cref="Stream.Dispose()" />; always, as the stream has no finalizer.</param>
    protected override void Dispose(bool disposing)
    {
        if (!disposed)
        {
            disposed = true;
            // First, so an answer a cancelled read left running can send nothing under zeroed keys.
            transport.Dispose();
            layer.Dispose();
            Handshake.Dispose();
        }

        base.Dispose(disposing);
    }

    private static TlsAlertException Unexpected() => new(TlsAlertDescription.UnexpectedMessage, false);

    // An answer a cancelled read left running comes first, whatever has been received already.
    private bool NeedsRecord => answer.IsUnfinished || (pendingOffset == pending.Length && !endOfStream);

    private void ThrowIfUnusable()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (failure is not null)
        {
            throw new TlsAlertException(failure.Alert, failure.IsFromServer) { IsMessageRefusedByHeader = failure.IsMessageRefusedByHeader, MessageFault = failure.MessageFault };
        }
    }

    private async Task ReceiveRecordAsync(CancellationToken cancellationToken)
    {
        if (!answer.IsUnfinished)
        {
            Task<byte[]?> record = layer.ReceiveAsync(cancellationToken);
            await ((Task)record).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            answer.Begin(TakeInAsync(record));
        }

        await answer.FinishAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task TakeInAsync(Task<byte[]?> received)
    {
        TlsAlertException? alert = await TryTakeInContentAsync(received).ConfigureAwait(false);
        if (alert is null)
        {
            return;
        }

        failure = alert;
        if (!alert.IsFromServer)
        {
            await layer.SendAlertAsync(alert.Alert, CancellationToken.None).ConfigureAwait(false);
        }

        throw alert;
    }

    private async Task<TlsAlertException?> TryTakeInContentAsync(Task<byte[]?> received)
    {
        try
        {
            await TakeInContentAsync(received).ConfigureAwait(false);
            return null;
        }
        catch (TlsAlertException alert)
        {
            return alert;
        }
    }

    private async Task TakeInContentAsync(Task<byte[]?> received)
    {
        byte[]? record = await received.ConfigureAwait(false);
        if (record is null)
        {
            // The transport ended without close_notify: the stream ends as SslStream's does, and
            // CloseNotifyReceived stays false for the caller to answer as curl does (ADR-0157).
            endOfStream = true;
            return;
        }

        Tls13RecordContent content = (TlsContentType)record[0] == TlsContentType.ApplicationData ? layer.Open(record) : throw Unexpected();
        switch (content.Type)
        {
            case TlsContentType.ApplicationData:
                pending = content.Content;
                pendingOffset = 0;
                break;
            case TlsContentType.Alert:
                ReceiveAlert(content.Content);
                break;
            case TlsContentType.Handshake:
                await ReceivePostHandshakeAsync(content.Content).ConfigureAwait(false);
                break;
            default:
                throw Unexpected();
        }
    }

    private void ReceiveAlert(byte[] content)
    {
        TlsAlertDescription alert = TlsAlertRecord.Decode(content);
        if (alert != TlsAlertDescription.CloseNotify)
        {
            throw new TlsAlertException(alert, true);
        }

        CloseNotifyReceived = true;
        endOfStream = true;
    }

    private async Task ReceivePostHandshakeAsync(byte[] content)
    {
        if (content.Length == 0)
        {
            throw Unexpected();
        }

        postHandshakeBytes.AddRange(content);
        while (true)
        {
            HandshakeMessageReadResult read = HandshakeMessageReader.Read(CollectionsMarshal.AsSpan(postHandshakeBytes), RefusalOf);
            if (read.Alert is { } alert)
            {
                throw new TlsAlertException(alert, false) { IsMessageRefusedByHeader = true };
            }

            if (read.Message is null)
            {
                return;
            }

            byte[] encoded = [.. postHandshakeBytes.Take(read.BytesConsumed)];
            postHandshakeBytes.RemoveRange(0, read.BytesConsumed);
            await ReceivePostHandshakeMessageAsync(read.Message, encoded).ConfigureAwait(false);
        }
    }

    // The record layer takes a KeyUpdate; whether any other message may come is the handshake's to say.
    private TlsAlertDescription? RefusalOf(HandshakeType type, int length) =>
        type == HandshakeType.KeyUpdate ? HandshakeMessageLimits.RefusalOf(type, length) : Handshake.RefusalOf(type, length);

    private async Task ReceivePostHandshakeMessageAsync(HandshakeMessage message, byte[] encoded)
    {
        if (message.Type == HandshakeType.KeyUpdate)
        {
            ReceiveKeyUpdate(message.Body);
            return;
        }

        // Only a CertificateRequest writes an answer, so only it waits for the write lock; a
        // NewSessionTicket must not stall behind an application write the transport is holding up.
        TlsHandshakeFailure? rejected = message.Type == HandshakeType.CertificateRequest
            ? await layer.AnswerCertificateRequestAsync(encoded, CancellationToken.None).ConfigureAwait(false)
            : Handshake.Receive(TlsEncryptionLevel.Application, encoded).Failure;
        if (rejected is not null)
        {
            throw new TlsAlertException(rejected.Alert, false) { MessageFault = rejected.MessageFault };
        }
    }

    /// <summary>Takes a KeyUpdate (RFC 8446 section 4.6.3), which must end its record because the keys change after it.</summary>
    private void ReceiveKeyUpdate(byte[] body)
    {
        if (postHandshakeBytes.Count > 0)
        {
            throw Unexpected();
        }

        if (body.Length != 1)
        {
            throw new TlsAlertException(TlsAlertDescription.DecodeError, false);
        }

        if (body[0] > 1)
        {
            throw new TlsAlertException(TlsAlertDescription.IllegalParameter, false);
        }

        layer.UpdateReadKeys();
        if (body[0] == 1)
        {
            layer.OweKeyUpdate();
        }
    }
}
