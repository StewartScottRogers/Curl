using System.Buffers.Binary;

namespace Curl.Tls;

/// <summary>
/// The TLS 1.2, 1.1 and 1.0 record layer over a caller's byte stream (RFC 5246 section
/// 6): it reads whole records off the transport and removes their protection with the
/// current <see cref="Tls12RecordReadState" />, and writes content under the current
/// <see cref="Tls12RecordWriteState" />; the connection switches each state at its
/// ChangeCipherSpec. Records written before the version is fixed carry
/// <paramref name="firstWriteVersion" />, the ClientHello record's version; after it, every
/// record read must carry the negotiated version. Writes are serialised, so an alert sent
/// from a read cannot interleave with an application write.
/// </summary>
/// <param name="transport">The byte stream the records travel over.</param>
/// <param name="firstWriteVersion">The version of the records written before the server picks one.</param>
internal sealed class Tls12RecordLayer(Stream transport, TlsProtocolVersion firstWriteVersion) : IDisposable
{
    private readonly SemaphoreSlim writeLock = new(1, 1);
    private readonly TlsRecordReader records = new(transport);
    private Tls12RecordReadState reader = Tls12RecordReadState.CreatePlaintext(TlsProtocolVersion.Tls10);
    private Tls12RecordWriteState writer = Tls12RecordWriteState.CreatePlaintext(firstWriteVersion);
    private TlsProtocolVersion? version;
    private Task<Tls12RecordContent?>? putBack;

    /// <summary>
    /// Fixes the version the server chose, once: plaintext records from here on carry it,
    /// and records read must carry it.
    /// </summary>
    public void FixVersion(TlsProtocolVersion negotiated)
    {
        if (version is null)
        {
            version = negotiated;
            SwitchWriteState(Tls12RecordWriteState.CreatePlaintext(negotiated));
        }
    }

    /// <summary>Puts a new read state in force, after the server's ChangeCipherSpec.</summary>
    public void SwitchReadState(Tls12RecordReadState state)
    {
        reader.Dispose();
        reader = state;
    }

    /// <summary>Puts a new write state in force, after the client's ChangeCipherSpec.</summary>
    public void SwitchWriteState(Tls12RecordWriteState state)
    {
        writer.Dispose();
        writer = state;
    }

    /// <summary>Gives the next <see cref="ReceiveAsync" /> a receive already started, whose record nobody has taken; one that is cancelled is started again.</summary>
    public void PutBack(Task<Tls12RecordContent?> receive) => putBack = receive;

    /// <summary>
    /// Reads one whole record and removes its protection. Returns <see langword="null" />
    /// when the transport ends, at a record boundary or inside a record. A cancelled read loses nothing.
    /// </summary>
    /// <exception cref="TlsAlertException">
    /// The record carries the wrong version (<c>protocol_version</c>), or fails its checks
    /// (<c>bad_record_mac</c>, <c>record_overflow</c>); the exception carries the alert to send.
    /// </exception>
    public async Task<Tls12RecordContent?> ReceiveAsync(CancellationToken cancellationToken)
    {
        if (putBack is { } started)
        {
            putBack = null;
            await ((Task)started).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            if (!started.IsCanceled)
            {
                return await started.ConfigureAwait(false);
            }
        }

        return await ReceiveFromTransportAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<Tls12RecordContent?> ReceiveFromTransportAsync(CancellationToken cancellationToken)
    {
        byte[]? record = await records.ReadAsync(ThrowIfHeaderRefused, cancellationToken).ConfigureAwait(false);
        if (record is null)
        {
            return null;
        }

        TlsContentType type = (TlsContentType)record[0];
        TlsDecodeResult<byte[]> content = reader.Unprotect(type, record[TlsRecordReader.HeaderLength..]);
        return content.Succeeded ? new Tls12RecordContent(type, content.Value, RecordVersion(record)) : throw new TlsAlertException(content.Alert!.Value, false) { ReadFault = content.ReadFault };
    }

    private static ushort RecordVersion(byte[] record) => BinaryPrimitives.ReadUInt16BigEndian(record.AsSpan(1));

    private void ThrowIfHeaderRefused(byte[] header)
    {
        TlsRecordHeader.ThrowIfMalformed(header);
        CheckVersion(RecordVersion(header));
    }

    /// <summary>Gets a value indicating whether the last <see cref="ReceiveAsync" /> ended with the transport closed inside a record.</summary>
    public bool EndedInsideRecord => records.EndedInsideRecord;

    /// <summary>Protects and sends <paramref name="content" /> as records of <paramref name="contentType" />, and flushes the transport.</summary>
    public Task SendAsync(TlsContentType contentType, ReadOnlyMemory<byte> content, CancellationToken cancellationToken) =>
        SendAsync(contentType, content, endsFlight: true, cancellationToken);

    /// <summary>
    /// Protects and writes <paramref name="content" /> as records of <paramref name="contentType" />, and flushes the
    /// transport once <paramref name="endsFlight" />, so a transport that holds writes until then sends a handshake flight
    /// in one piece, as OpenSSL does (BL-7274).
    /// </summary>
    public async Task SendAsync(TlsContentType contentType, ReadOnlyMemory<byte> content, bool endsFlight, CancellationToken cancellationToken)
    {
        await writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        await SendUnderLockAsync(contentType, content, endsFlight, cancellationToken).ConfigureAwait(false);
    }

    private async Task SendUnderLockAsync(TlsContentType contentType, ReadOnlyMemory<byte> content, bool endsFlight, CancellationToken cancellationToken)
    {
        try
        {
            await transport.WriteAsync(writer.Protect(contentType, content.Span), cancellationToken).ConfigureAwait(false);
            if (endsFlight)
            {
                await transport.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            writeLock.Release();
        }
    }

    /// <summary>
    /// Sends <paramref name="alert" /> under the current write state: <c>close_notify</c> as a
    /// warning, every other alert as fatal. A transport that fails meanwhile is ignored,
    /// since the alert is the last thing sent. A fatal alert is not sent while another write is under way: the server may
    /// be reading nothing, and OpenSSL drops it then too (BL-7325).
    /// </summary>
    public async Task SendAlertAsync(TlsAlertDescription alert, CancellationToken cancellationToken)
    {
        bool closes = alert == TlsAlertDescription.CloseNotify;
        if (!await writeLock.WaitAsync(closes ? Timeout.Infinite : 0, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            await SendUnderLockAsync(TlsContentType.Alert, new byte[] { closes ? (byte)1 : (byte)2, (byte)alert }, endsFlight: true, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            // The alert is best effort: the connection is failing or closing either way.
        }
    }

    /// <summary>Zeroes the keys; the transport stays open for its owner.</summary>
    public void Dispose()
    {
        reader.Dispose();
        writer.Dispose();
        writeLock.Dispose();
    }

    // Before the ServerHello any TLS version is accepted; OpenSSL answers a record of
    // another major version ("wrong version number") and, after it, one of another version
    // with protocol_version.
    private void CheckVersion(ushort recordVersion)
    {
        bool fits = version is { } negotiated ? recordVersion == (ushort)negotiated : recordVersion >> 8 == 3;
        if (!fits)
        {
            throw new TlsAlertException(TlsAlertDescription.ProtocolVersion, false);
        }
    }
}
