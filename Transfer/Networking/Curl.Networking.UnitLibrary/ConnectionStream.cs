using System.Net.Sockets;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Presents an <see cref="IConnection" /> as the <see cref="Stream" /> an
/// <see cref="System.Net.Security.SslStream" /> runs over. Only the asynchronous members
/// carry bytes, because <see cref="IConnection" /> has no synchronous ones. Disposing the
/// stream leaves the connection open, its owner disposing it, unless the stream was made
/// its owner: then <see cref="DisposeAsync" /> disposes it too, as the KDC transport's
/// caller disposes only the stream it was given.
/// </summary>
/// <param name="connection">The plaintext connection to read from and write to.</param>
/// <param name="ownsConnection">Whether <see cref="DisposeAsync" /> disposes <paramref name="connection" />.</param>
internal sealed class ConnectionStream(IConnection connection, bool ownsConnection = false) : Stream
{
    /// <summary>Disposes the stream, and the connection when the stream owns it.</summary>
    /// <returns>A task that completes when both are disposed.</returns>
    public override async ValueTask DisposeAsync()
    {
        if (ownsConnection)
        {
            await connection.DisposeAsync().ConfigureAwait(false);
        }

        await base.DisposeAsync().ConfigureAwait(false);
    }

    /// <inheritdoc />
    public override bool CanRead => true;

    /// <inheritdoc />
    public override bool CanWrite => true;

    /// <inheritdoc />
    public override bool CanSeek => false;

    /// <summary>Not supported: a connection has no length.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override long Length => throw new NotSupportedException();

    /// <summary>Not supported: a connection has no position.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>
    /// Gets a value indicating whether a read into a non-empty buffer has returned 0: the
    /// connection underneath has ended. <see cref="SslStreamConnection" /> reads it to tell a
    /// bare end from the server's <c>close_notify</c>, which <c>SslStream</c> does not say.
    /// </summary>
    public bool TransportEnded { get; private set; }

    /// <summary>Gets a value indicating whether the connection has failed a write (<see cref="HandshakeWriteFailedException" />).</summary>
    public bool HasWriteFailed { get; private set; }

    private async ValueTask WriteConnectionAsync(ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        try
        {
            await connection.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            HasWriteFailed = true;
            throw;
        }
    }

    /// <summary>
    /// Gets or sets the detector every byte read is shown to, so the Schannel build can tell a
    /// TLS 1.3 session ticket arrived (BL-1089); <see langword="null" /> shows them to none.
    /// </summary>
    public SessionTicketRecordDetector? TicketRecords { get; set; }

    /// <summary>
    /// Gets or sets the reader every byte read is shown to, so the OpenSSL build can name the
    /// key-exchange group and the server's signature type the handshake chose (BL-4041);
    /// <see langword="null" /> shows them to none.
    /// </summary>
    public ServerHandshakeRecordReader? HandshakeRecords { get; set; }

    /// <summary>
    /// Gets or sets whether writes after the first read are held back until the next read, the
    /// first write once this is cleared, or <see cref="ReleaseHeldWritesAsync" />. The Schannel
    /// build uses it to keep a TLS 1.3 client's final flight off the wire until the server
    /// certificate was judged, so a refused certificate ends the handshake before it completes
    /// for the server, as curl's Schannel build does (CGR-228).
    /// </summary>
    public bool HoldsWritesAfterFirstRead { get; set; }

    private MemoryStream? _heldWrites;

    private bool _hasRead;

    /// <summary>Sends the writes held back, if any, and stops holding.</summary>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns>A task that completes when the held bytes are written.</returns>
    public async ValueTask ReleaseHeldWritesAsync(CancellationToken cancellationToken)
    {
        HoldsWritesAfterFirstRead = false;
        await SendHeldWritesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask SendHeldWritesAsync(CancellationToken cancellationToken)
    {
        if (_heldWrites is not { } held)
        {
            return;
        }

        _heldWrites = null;
        await WriteConnectionAsync(held.ToArray(), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets whether writes are held until <see cref="FlushAsync" /> and then sent as one. The hand-built client flushes once per
    /// handshake flight: a server that refuses the first message of a flight and closes would answer the rest, sent on its own, with
    /// a reset, which can discard the alert before it is read. OpenSSL sends each flight in one write too (BL-7274).
    /// </summary>
    public bool HoldsWritesUntilFlushed { get; init; }

    private readonly MemoryStream _unflushedWrites = new();

    // The next read-ahead chunk no read has taken, and what the last one taken read that no read has taken yet.
    private Task<ReadAheadChunk>? _readAhead;

    private ReadOnlyMemory<byte> _readAheadBytes;

    // One read of the read-ahead: the bytes it read (none at the end) and the read posted after it, if any.
    private sealed record ReadAheadChunk(ReadOnlyMemory<byte> Bytes, Task<ReadAheadChunk>? Next);

    /// <summary>
    /// Starts reading the connection now, one read after another until the connection ends or fails or
    /// <see cref="ReadAheadLimit" /> bytes wait, and serves the next reads from what was read. curl's
    /// Schannel build under <c>-k</c> is reading by the time a TLS 1.3 server that refuses its client
    /// certificate sends its alert, so it reads the alert even when the server resets the socket at once;
    /// without a read waiting, the reset discards the alert and only the socket error is left (STD-253, BL-6440).
    /// It reads just as early where no certificate was asked for, so a reset at once is its failed receive (BL-7416).
    /// A read already posted (<see cref="PostsReadBeforeFlush" />) is kept, and the reading goes on after it.
    /// </summary>
    public void StartReadAhead()
    {
        ReadsAhead = true;
        _readAhead = _readAhead is { } posted ? ReadOnAfterAsync(posted) : ReadAheadAsync(ReadAheadLimit);
    }

    /// <summary>Gets whether <see cref="StartReadAhead" /> was called.</summary>
    public bool ReadsAhead { get; private set; }

    private async Task<ReadAheadChunk> ReadOnAfterAsync(Task<ReadAheadChunk> posted)
    {
        var chunk = await posted.ConfigureAwait(false);
        return chunk.Bytes.IsEmpty ? chunk : chunk with { Next = ReadAheadAsync(ReadAheadLimit - chunk.Bytes.Length) };
    }

    /// <summary>Gets whether a read-ahead was started and still holds, or is still reading, bytes no read has taken.</summary>
    public bool HasReadAheadBytes => _readAhead is not null || !_readAheadBytes.IsEmpty;

    /// <summary>
    /// Gets or sets whether a read ends at the end of a TLS record, the bytes received past it held for the next read.
    /// <see cref="System.Net.Security.SslStream" /> decrypts every whole record it holds in one read and drops what it has
    /// decrypted when one of them fails, so <see cref="SslStreamConnection" /> hands it one record at a time (STD-530, ADR-1719).
    /// </summary>
    public bool EndsReadsAtRecordEnds { get; set; }

    /// <summary>
    /// Gets or sets whether a read takes held bytes only, failing with a <see cref="NoHeldBytesException" /> where it
    /// would wait on the connection.
    /// </summary>
    public bool ReadsHeldBytesOnly { get; set; }

    // Received past the end of the record the last read ended at, from a record's first byte on.
    private ReadOnlyMemory<byte> _heldBytes;

    private readonly TlsRecordBoundaryFinder _receivedRecords = new();

    /// <summary>Gets whether bytes received past the end of the last record read are held.</summary>
    public bool HoldsBytes => !_heldBytes.IsEmpty;

    /// <summary>Gets whether <see cref="ReadPlaintextAsync" /> may have bytes to read that the connection no longer has.</summary>
    public bool MayHavePlaintextBeforeConnection => HoldsBytes || HasReadAheadBytes;

    /// <summary>Gets whether the held bytes begin with a whole record of content type <c>application_data</c>.</summary>
    public bool HoldsWholeApplicationDataRecord => TlsRecordBoundaryFinder.StartsWithWholeApplicationDataRecord(_heldBytes.Span);

    private int TakeHeldBytes(Span<byte> buffer)
    {
        var taken = Math.Min(buffer.Length, _heldBytes.Length);
        _heldBytes.Span[..taken].CopyTo(buffer);
        _heldBytes = _heldBytes[taken..];
        return taken;
    }

    private int TakeHeldBytesToRecordEnd(Span<byte> buffer)
    {
        if (!HoldsBytes)
        {
            throw new NoHeldBytesException();
        }

        var available = _heldBytes.Span[..Math.Min(buffer.Length, _heldBytes.Length)];
        return TakeHeldBytes(buffer[.._receivedRecords.TakeToRecordEnd(available)]);
    }

    // Follows the records in what the connection delivered, and holds what is past the end of the first when reads end there.
    private int EndAtRecordEnd(ReadOnlySpan<byte> received)
    {
        var end = _receivedRecords.TakeToRecordEnd(received);
        if (EndsReadsAtRecordEnds)
        {
            _heldBytes = received[end..].ToArray();
            return end;
        }

        while (end < received.Length)
        {
            end += _receivedRecords.TakeToRecordEnd(received[end..]);
        }

        return end;
    }

    /// <summary>
    /// Reads the held bytes first, then what the read-ahead read, then the connection, once TLS has ended: the bytes that follow
    /// <c>close_notify</c> are plain text, and the read that took it, or the read-ahead's posted read, may already have taken them (STD-429).
    /// </summary>
    /// <param name="buffer">Where the bytes go.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The number of bytes read; 0 at the end of the connection.</returns>
    public ValueTask<int> ReadPlaintextAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
        HoldsBytes ? ValueTask.FromResult(TakeHeldBytes(buffer.Span)) : ReadConnectionAsync(buffer, cancellationToken);

    /// <summary>
    /// Returns, without taking them, the bytes the read-ahead has already read that no read has taken, in the order
    /// read, at most <paramref name="limit" />; reads still posted are not waited for (STD-343).
    /// </summary>
    /// <param name="limit">The most bytes returned.</param>
    /// <returns>The bytes; none when no read-ahead was started or it holds none yet.</returns>
    public async ValueTask<ReadOnlyMemory<byte>> PeekReadAheadBytesAsync(int limit)
    {
        var waiting = new MemoryStream();
        waiting.Write(_readAheadBytes.Span[..Math.Min(limit, _readAheadBytes.Length)]);
        for (var pending = _readAhead; waiting.Length < limit && pending is { IsCompletedSuccessfully: true };)
        {
            var chunk = await pending.ConfigureAwait(false);
            waiting.Write(chunk.Bytes.Span[..Math.Min(limit - (int)waiting.Length, chunk.Bytes.Length)]);
            pending = chunk.Next;
        }

        return waiting.ToArray();
    }

    /// <summary>Gets the most bytes the read-ahead holds before it stops reading.</summary>
    internal const int ReadAheadLimit = 64 * 1024;

    // Room for a TLS record of the largest size, header included.
    private const int ReadAheadSize = 16 * 1024 + 2048 + 5;

    private async Task<ReadAheadChunk> ReadAheadAsync(int room)
    {
        var buffer = new byte[ReadAheadSize];
        var count = await connection.ReadAsync(buffer, CancellationToken.None).ConfigureAwait(false);
        var next = count > 0 && room > count ? ReadAheadAsync(room - count) : null;
        return new ReadAheadChunk(buffer.AsMemory(0, count), next);
    }

    /// <summary>
    /// Reads the connection once more, after TLS has failed on it, to tell how it ends: a read the server's
    /// reset aborts, where a graceful close, more bytes or <paramref name="wait" /> passing with neither tells
    /// otherwise. A Schannel-build read that decrypted a refusal alert asks it, since curl, reading later, has
    /// lost such an alert to the reset (STD-253, BL-6494).
    /// </summary>
    /// <param name="wait">How long to wait for the connection to end.</param>
    /// <param name="timeProvider">The clock <paramref name="wait" /> is measured on.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns><see langword="true" /> when the read ended in a reset or an abort.</returns>
    public async ValueTask<bool> EndsInResetAsync(TimeSpan wait, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        using var waited = new CancellationTokenSource(wait, timeProvider);
        using var readCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, waited.Token);
        try
        {
            await ReadConnectionAsync(new byte[ReadAheadSize], readCancellation.Token).ConfigureAwait(false);
            return false;
        }
        catch (IOException failure) when (IsReset(failure))
        {
            return true;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <summary>
    /// Tells whether the read-ahead has already met the server's reset, waiting for nothing: its next read failed with it, or
    /// found the server's end, after which the reset that answers a request sent too late fails the read behind it (BL-7601).
    /// </summary>
    /// <param name="cancellationToken">Cancels the read behind the server's end.</param>
    /// <returns><see langword="true" /> when the connection has been reset or aborted.</returns>
    public async ValueTask<bool> HasReadAheadMetResetAsync(CancellationToken cancellationToken)
    {
        if (_readAhead is not { IsCompleted: true } ended)
        {
            return false;
        }

        try
        {
            var chunk = await ended.ConfigureAwait(false);
            if (chunk.Bytes.IsEmpty)
            {
                await connection.ReadAsync(new byte[1], cancellationToken).ConfigureAwait(false);
            }

            return false;
        }
        catch (IOException failure)
        {
            return IsReset(failure);
        }
    }

    private static bool IsReset(IOException failure) =>
        failure.InnerException is SocketException { SocketErrorCode: SocketError.ConnectionReset or SocketError.ConnectionAborted };

    /// <summary>
    /// Gets a value indicating whether every read fails with an <see cref="IOException" />: the OpenSSL build sends its
    /// ClientHello and then fails on trust anchors it cannot load, reading nothing of the answer (STD-451, BL-6710).
    /// </summary>
    public bool RefusesReads { get; init; }

    /// <summary>Gets what finds the header of each TLS record the connection receives, for the OpenSSL build's trace.</summary>
    public TlsRecordHeaderTap? ReceivedRecordHeaders { get; init; }

    /// <summary>Gets what finds the header of each TLS record the connection sends, for the OpenSSL build's trace.</summary>
    public TlsRecordHeaderTap? SentRecordHeaders { get; init; }

    /// <inheritdoc />
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (RefusesReads)
        {
            throw new IOException("The trust anchors failed to load before the answer was read.");
        }

        return HoldsBytes || ReadsHeldBytesOnly
            ? TakeHeldBytesToRecordEnd(buffer.Span)
            : await ReceiveAsync(buffer, cancellationToken).ConfigureAwait(false);
    }

    // Reads the connection, after sending the writes held back, and shows what arrived to everything watching the records.
    private async ValueTask<int> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        PostReadBeforeSending(finalFlight: _heldWrites is not null);
        await SendHeldWritesAsync(cancellationToken).ConfigureAwait(false);
        _hasRead = true;
        var read = await ReadConnectionAsync(buffer, cancellationToken).ConfigureAwait(false);
        TransportEnded |= read == 0 && !buffer.IsEmpty;
        ObserveRecordStart(buffer.Span[..read]);
        ReceivedRecordHeaders?.Observe(buffer.Span[..read]);
        TicketRecords?.ObserveReceived(buffer.Span[..read]);
        HandshakeRecords?.Append(buffer.Span[..read]);
        return EndAtRecordEnd(buffer.Span[..read]);
    }

    /// <summary>
    /// Gets or sets a value indicating whether a <see cref="FlushAsync" /> made once something has been read posts a read
    /// before it sends. The Schannel build's hand-built handshake sets it, so its final flight is met as
    /// <see cref="HoldsWritesAfterFirstRead" /> meets <c>SslStream</c>'s (BL-7425, ADR-1992).
    /// </summary>
    public bool PostsReadBeforeFlush { get; set; }

    // One read, posted before the handshake's final flight goes out. A server that resets as soon as it has answered it, as
    // after its TLS 1.2 Finished, has that answer delivered into a read already waiting, where a read posted afterwards
    // finds the reset has discarded it and the handshake fails (exit 35); curl has the answer, so its request fails
    // instead, exit 55 (BL-7425, ADR-1992). Read into a buffer of its own, since SslStream first asks with an empty one.
    private void PostReadBeforeSending(bool finalFlight)
    {
        if (finalFlight && !HasReadAheadBytes)
        {
            _readAhead = ReadAheadAsync(room: 0);
        }
    }

    // The first five bytes the connection delivered: the first record's header, its content type, version and length.
    private readonly byte[] _recordStart = new byte[RecordHeaderLength];

    private int _recordStartCount;

    private void ObserveRecordStart(ReadOnlySpan<byte> received)
    {
        var taken = Math.Min(_recordStart.Length - _recordStartCount, received.Length);
        received[..taken].CopyTo(_recordStart.AsSpan(_recordStartCount));
        _recordStartCount += taken;
    }

    /// <summary>
    /// Gets a value indicating whether the first record the server sent had a TLS content type (20 to 23) and a
    /// major version above 3. <see cref="System.Net.Security.SslStream" />'s exception does not say so, and the Schannel
    /// build reports such a record as <c>SEC_E_INVALID_PARAMETER</c> where any other malformed first record is
    /// <c>SEC_E_INVALID_TOKEN</c> (STD-370, BL-6594).
    /// </summary>
    public bool FirstRecordVersionAboveTls =>
        _recordStartCount >= 2 && _recordStart[0] is >= 20 and <= 23 && _recordStart[1] > 3;

    /// <summary>Gets a value indicating whether the first byte the server sent was a record's content type of <c>alert</c> (21) (STD-407).</summary>
    public bool FirstRecordIsAlert => _recordStartCount >= 1 && _recordStart[0] == AlertContentType;

    /// <summary>
    /// Gets a value indicating whether the first byte the server sent was <c>0x80</c>, the start of an SSLv2-format record header,
    /// which <see cref="System.Net.Security.SslStream" /> waits on rather than rejects (STD-407).
    /// </summary>
    public bool FirstRecordIsSslv2Header => _recordStartCount >= 1 && _recordStart[0] == Sslv2HeaderFirstByte;

    /// <summary>
    /// Gets a value indicating whether the first record the server sent had a TLS content type (20 to 23) and a
    /// length above the 16384 bytes a TLS record's plaintext may hold. The OpenSSL build refuses such a record,
    /// which every handshake record is until encryption starts, with <c>data length too long</c>, where
    /// <see cref="System.Net.Security.SslStream" />'s own exception may be only the end of the stream (STD-497).
    /// </summary>
    public bool FirstRecordExceedsPlaintextLimit =>
        _recordStartCount == RecordHeaderLength
        && _recordStart[0] is >= 20 and <= 23
        && ((_recordStart[3] << 8) | _recordStart[4]) > MaximumRecordPlaintextLength;

    private const int RecordHeaderLength = 5;

    private const int MaximumRecordPlaintextLength = 16384;

    private const byte AlertContentType = 21;

    private const byte Sslv2HeaderFirstByte = 0x80;

    // Serves the read from what the read-ahead read first, the connection once that is all taken.
    private async ValueTask<int> ReadConnectionAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (_readAheadBytes.IsEmpty && _readAhead is { } pending)
        {
            var chunk = await pending.WaitAsync(cancellationToken).ConfigureAwait(false);
            _readAhead = chunk.Next;
            _readAheadBytes = chunk.Bytes;
            if (chunk.Bytes.IsEmpty)
            {
                return 0;
            }
        }

        if (_readAheadBytes.IsEmpty)
        {
            return await connection.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        }

        var taken = Math.Min(buffer.Length, _readAheadBytes.Length);
        _readAheadBytes[..taken].CopyTo(buffer);
        _readAheadBytes = _readAheadBytes[taken..];
        return taken;
    }

    /// <inheritdoc />
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    /// <inheritdoc />
    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        SentRecordHeaders?.Observe(buffer.Span);
        if (HoldsWritesUntilFlushed)
        {
            _unflushedWrites.Write(buffer.Span);
            return;
        }

        if (HoldsWritesAfterFirstRead && _hasRead)
        {
            (_heldWrites ??= new MemoryStream()).Write(buffer.Span);
            return;
        }

        await SendHeldWritesAsync(cancellationToken).ConfigureAwait(false);
        await WriteConnectionAsync(buffer, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    /// <inheritdoc />
    public override async Task FlushAsync(CancellationToken cancellationToken)
    {
        if (_unflushedWrites.Length > 0)
        {
            ReadOnlyMemory<byte> unflushed = _unflushedWrites.ToArray();
            _unflushedWrites.SetLength(0);
            PostReadBeforeSending(finalFlight: PostsReadBeforeFlush && _hasRead);
            await WriteConnectionAsync(unflushed, cancellationToken).ConfigureAwait(false);
        }

        await connection.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Not supported: the connection has no synchronous read.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <summary>Not supported: the connection has no synchronous write.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <summary>Not supported: the connection has no synchronous flush.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override void Flush() => throw new NotSupportedException();

    /// <summary>Not supported: a connection cannot seek.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <summary>Not supported: a connection has no length.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override void SetLength(long value) => throw new NotSupportedException();
}
