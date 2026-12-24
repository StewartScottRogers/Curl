using System.Runtime.InteropServices;

namespace Curl.Tls;

/// <summary>
/// A connected TLS 1.2, 1.1 or 1.0 client, read and written like the stream
/// <c>SslStream</c> gives: writes go out as protected application data records of at most
/// 2^14 bytes (after an empty one in TLS 1.0 CBC unless
/// <see cref="Tls12ClientSettings.InsertEmptyFragment" /> is off), reads return application
/// data. A read that takes in a server's HelloRequest renegotiates before it returns, as OpenSSL's
/// <c>SSL_read</c> does, writes waiting meanwhile (ADR-1760). <c>close_notify</c>
/// ends the stream, and so does the transport ending without one, as with
/// <c>SslStream</c>: <see cref="CloseNotifyReceived" /> tells the two apart, so the caller
/// can fail an unfinished transfer with curl's exit 56 (ADR-0157). Any other alert, or a
/// record that fails its checks, fails the stream with a <see cref="TlsAlertException" />,
/// the alert sent to the server first when the client raised it. The stream is
/// asynchronous only: the synchronous <c>Read</c> and <c>Write</c> throw
/// <see cref="NotSupportedException" />.
/// </summary>
public sealed class Tls12ClientStream : Stream
{
    private readonly Stream transport;
    private readonly Tls12RecordLayer layer;
    private readonly Tls12ClientConnection connection;
    private readonly List<byte> postHandshakeBytes = [];
    private readonly SemaphoreSlim writesAllowed = new(1, 1);
    private byte[] pending = [];
    private int pendingOffset;
    private bool endOfStream;
    private bool shutdownSent;
    private bool disposed;
    private TlsAlertException? failure;

    internal Tls12ClientStream(Stream transport, Tls12RecordLayer layer, Tls12ClientConnection connection)
    {
        this.transport = transport;
        this.layer = layer;
        this.connection = connection;
        Handshake = connection.Handshake;
    }

    /// <summary>Gets the handshake that completed last, the first or a renegotiation: the negotiated version, suite, group, ALPN protocol, server certificates and the session to resume.</summary>
    public Tls12ClientHandshake Handshake { get; private set; }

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

        while (pendingOffset == pending.Length && !endOfStream)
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
            if (pendingOffset == pending.Length && !endOfStream)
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
            await writesAllowed.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                ThrowIfUnusable();
                await layer.SendAsync(TlsContentType.ApplicationData, buffer, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                writesAllowed.Release();
            }
        }
    }

    /// <inheritdoc />
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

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

    /// <summary>Zeroes the keys and disposes the transport, without sending <c>close_notify</c> (<see cref="ShutdownAsync" /> sends it).</summary>
    /// <param name="disposing">Whether the call comes from <see cref="Stream.Dispose()" />; always, as the stream has no finalizer.</param>
    protected override void Dispose(bool disposing)
    {
        if (!disposed)
        {
            disposed = true;
            layer.Dispose();
            transport.Dispose();
        }

        base.Dispose(disposing);
    }

    private static TlsAlertException Unexpected() => new(TlsAlertDescription.UnexpectedMessage, false);

    private void ThrowIfUnusable()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (failure is not null)
        {
            throw new TlsAlertException(failure.Alert, failure.IsFromServer) { IsMessageRefusedByHeader = failure.IsMessageRefusedByHeader };
        }
    }

    private async Task ReceiveRecordAsync(CancellationToken cancellationToken)
    {
        TlsAlertException? alert = await TryReceiveRecordContentAsync(cancellationToken).ConfigureAwait(false);
        if (alert is null)
        {
            return;
        }

        failure = alert;
        if (!alert.IsFromServer)
        {
            await layer.SendAlertAsync(alert.Alert, cancellationToken).ConfigureAwait(false);
        }

        throw alert;
    }

    private async Task<TlsAlertException?> TryReceiveRecordContentAsync(CancellationToken cancellationToken)
    {
        try
        {
            await ReceiveRecordContentAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }
        catch (TlsAlertException alert)
        {
            return alert;
        }
    }

    private async Task ReceiveRecordContentAsync(CancellationToken cancellationToken)
    {
        Tls12RecordContent? record = await layer.ReceiveAsync(cancellationToken).ConfigureAwait(false);
        if (record is null)
        {
            // The transport ended without close_notify: the stream ends as SslStream's does, and
            // CloseNotifyReceived stays false for the caller to answer as curl does (ADR-0157).
            endOfStream = true;
            return;
        }

        switch (record.Type)
        {
            case TlsContentType.ApplicationData:
                KeepApplicationData(record.Content);
                break;
            case TlsContentType.Alert:
                ReceiveAlert(record.Content);
                break;
            case TlsContentType.Handshake:
                await ReceivePostHandshakeAsync(record.Content, cancellationToken).ConfigureAwait(false);
                break;
            default:
                throw Unexpected();
        }
    }

    // The last record is read to its end before the next is received, but a renegotiation may keep several.
    private void KeepApplicationData(byte[] content)
    {
        pending = pendingOffset == pending.Length ? content : [.. pending, .. content];
        pendingOffset = 0;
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

    /// <summary>Takes handshake content after completion: a HelloRequest, whole or split across records, renegotiates; any other message is unexpected.</summary>
    private async Task ReceivePostHandshakeAsync(byte[] content, CancellationToken cancellationToken)
    {
        postHandshakeBytes.AddRange(content);
        HandshakeMessage? helloRequest = null;
        while (true)
        {
            HandshakeMessageReadResult read = HandshakeMessageReader.Read(CollectionsMarshal.AsSpan(postHandshakeBytes), RefusalOf);
            if (read.Message is null)
            {
                ThrowIfFailed(read);
                break;
            }

            postHandshakeBytes.RemoveRange(0, read.BytesConsumed);
            helloRequest = read.Message;
        }

        // The rest of a second HelloRequest is waited for, and once close_notify is sent there is nothing to renegotiate for.
        if (helloRequest is not null && postHandshakeBytes.Count == 0 && !shutdownSent)
        {
            await RenegotiateAsync(helloRequest.Encode(), cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task RenegotiateAsync(byte[] helloRequest, CancellationToken cancellationToken)
    {
        await writesAllowed.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            endOfStream = !await connection.RenegotiateAsync(helloRequest, KeepApplicationData, cancellationToken).ConfigureAwait(false);
        }
        catch (TlsAlertException alert) when (alert.IsFromServer && alert.Alert == TlsAlertDescription.CloseNotify)
        {
            CloseNotifyReceived = true;
            endOfStream = true;
        }
        finally
        {
            writesAllowed.Release();
        }

        if (!endOfStream)
        {
            Handshake = connection.Handshake;
        }
    }

    private static void ThrowIfFailed(HandshakeMessageReadResult read)
    {
        if (read.Alert is { } alert)
        {
            throw new TlsAlertException(alert, false) { IsMessageRefusedByHeader = true };
        }
    }

    // Only a HelloRequest, which has no body, may come once connected.
    private static TlsAlertDescription? RefusalOf(HandshakeType type, int length) =>
        type == HandshakeType.HelloRequest ? HandshakeMessageLimits.RefusalInTls12Of(type, length) : TlsAlertDescription.UnexpectedMessage;
}
