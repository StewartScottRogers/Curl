namespace Curl.Extended.Protocol.Amqp0.Client;

/// <summary>An output stream that accepts every write but fails when flushed, as a buffered output to a closed pipe does.</summary>
internal sealed class UnflushableOutputStream : MemoryStream
{
    public override Task FlushAsync(CancellationToken cancellationToken) => throw new IOException("pipe closed");
}
