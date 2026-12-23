namespace Curl.Protocol.Abstractions;

/// <summary>
/// How a handler says that the bytes it has written cannot be fetched again, such as a message the server no longer
/// holds, so <c>--retry</c> keeps them in an <c>-o</c> file instead of emptying it before the next attempt (ADR-1692).
/// A handler whose repeat fetches the same bytes, as every protocol of curl's own does here, never declares it.
/// </summary>
/// <remarks>
/// Like <see cref="OutputDeliveryConfirmation" />, the declaration travels with the asynchronous flow of a flush, so
/// every stream wrapped around the output passes it on by forwarding <see cref="Stream.FlushAsync(CancellationToken)" />
/// alone. It reaches the output when the message is written, so it survives a <c>-m</c> timeout that replaces the
/// handler's result.
/// </remarks>
public static class UnrepeatableOutput
{
    private static readonly AsyncLocal<bool> Declared = new();

    /// <summary>Gets a value indicating whether the flush now running declares the written bytes unrepeatable.</summary>
    public static bool IsDeclared => Declared.Value;

    /// <summary>
    /// Flushes <paramref name="output" />, declaring that the bytes written to it so far cannot be fetched again. A
    /// handler calls this after writing a message's body and before it acknowledges the message.
    /// </summary>
    /// <param name="output">The transfer's output.</param>
    /// <param name="cancellationToken">Cancels the flush.</param>
    /// <returns>A task that completes when the output is flushed.</returns>
    /// <exception cref="IOException">The flush failed.</exception>
    public static async Task FlushDeclaringUnrepeatableAsync(Stream output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(output);

        // An async method restores the caller's value when it returns, so the declaration ends with this flush.
        Declared.Value = true;
        await output.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}
