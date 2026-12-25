namespace Curl.Protocol.Abstractions;

/// <summary>
/// How a handler that acknowledges messages learns whether the bytes it wrote really reached the output, before it
/// tells the server so (ADR-1688). A transfer's output may hide a failed write or flush until the transfer ends, as
/// curl's buffered standard output does; a flush made through <see cref="FlushConfirmingDeliveryAsync" /> may not.
/// </summary>
/// <remarks>
/// The request travels with the asynchronous flow of the flush, not through an argument, so every stream wrapped
/// around the output passes it on by forwarding <see cref="Stream.FlushAsync(CancellationToken)" /> alone. A stream
/// that can hide a failure reads <see cref="IsRequested" /> in its <c>FlushAsync</c> and throws an
/// <see cref="IOException" /> when any byte written to it was lost.
/// </remarks>
public static class OutputDeliveryConfirmation
{
    private static readonly AsyncLocal<bool> Requested = new();

    /// <summary>Gets a value indicating whether the flush now running must throw if any written byte was lost.</summary>
    public static bool IsRequested => Requested.Value;

    /// <summary>
    /// Flushes <paramref name="output" /> and fails unless every byte written to it was delivered. A handler calls this
    /// after writing a message's body and acknowledges the message only when it returns.
    /// </summary>
    /// <param name="output">The transfer's output.</param>
    /// <param name="cancellationToken">Cancels the flush.</param>
    /// <returns>A task that completes when the bytes are delivered.</returns>
    /// <exception cref="IOException">A write or flush of the output failed, now or earlier.</exception>
    public static async Task FlushConfirmingDeliveryAsync(Stream output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(output);

        // An async method restores the caller's value when it returns, so the request ends with this flush.
        Requested.Value = true;
        await output.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}
