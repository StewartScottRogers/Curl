namespace Curl.Networking.Fakes;

/// <summary>
/// Wraps the server end of an <see cref="InMemoryDuplexStream" /> pair so that a TLS 1.2 server
/// refuses the client's answer to its CertificateRequest as <c>openssl s_server -Verify 1</c>
/// does: once the server has written its first flight (ServerHello to ServerHelloDone), its next
/// read sends the client a fatal handshake_failure alert record and ends the server's stream.
/// A .NET server cannot stand in for that on its own: on every platform it lets the client
/// finish the handshake and refuses the missing certificate only afterwards.
/// </summary>
public sealed class ClientCertificateRefusingServerStream(InMemoryDuplexStream serverEnd) : Stream
{
    /// <summary>A TLS 1.2 alert record: level fatal (2), description handshake_failure (40).</summary>
    private static readonly byte[] HandshakeFailureAlert = [0x15, 0x03, 0x03, 0x00, 0x02, 0x02, 0x28];

    private bool _serverHasWritten;

    /// <summary>Gets a value indicating whether the alert was sent to the client.</summary>
    public bool AlertSent { get; private set; }

    /// <inheritdoc />
    public override bool CanRead => true;

    /// <inheritdoc />
    public override bool CanWrite => true;

    /// <inheritdoc />
    public override bool CanSeek => false;

    /// <inheritdoc />
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc />
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <inheritdoc />
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (!_serverHasWritten)
        {
            return await serverEnd.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        }

        if (AlertSent)
        {
            return 0;
        }

        await serverEnd.WriteAsync(HandshakeFailureAlert, cancellationToken).ConfigureAwait(false);
        AlertSent = true;
        await serverEnd.DisposeAsync().ConfigureAwait(false);
        return 0;
    }

    /// <inheritdoc />
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    /// <inheritdoc />
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        _serverHasWritten = true;
        return serverEnd.WriteAsync(buffer, cancellationToken);
    }

    /// <inheritdoc />
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    /// <inheritdoc />
    public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public override void Flush()
    {
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException();
}
