using Curl.Protocol.Abstractions;

namespace Curl.Authentication;

/// <summary>
/// Runs the first step on the primary context, and only when that answers
/// <paramref name="fallBackOn" /> disposes it and runs the whole exchange on the fallback
/// instead. Every later step stays on whichever answered the first. ADR-0142's "G, else S+K"
/// is the system GSS-API context falling back to the hand-built one on
/// <see cref="SecurityContextStatus.NoMechanism" />; ADR-1554's <c>--delegation policy</c> is the
/// hand-built context falling back to the system one on <see cref="SecurityContextStatus.NoCredentials" />.
/// </summary>
/// <param name="primary">The context that answers the first step.</param>
/// <param name="createFallback">Makes the context that takes over when the first step answers <paramref name="fallBackOn" />.</param>
/// <param name="fallBackOn">The first step's status that hands the exchange to the fallback.</param>
internal sealed class FallbackSecurityContext(ISecurityContext primary, Func<ISecurityContext> createFallback, SecurityContextStatus fallBackOn) : ISecurityContext
{
    private ISecurityContext current = primary;
    private bool firstStepTaken;

    /// <inheritdoc />
    public bool IsCompleted => current.IsCompleted;

    /// <inheritdoc />
    public async ValueTask<SecurityContextStep> NextTokenAsync(ReadOnlyMemory<byte> incomingToken, CancellationToken cancellationToken)
    {
        bool mayFallBack = !firstStepTaken;
        firstStepTaken = true;
        SecurityContextStep step = await current.NextTokenAsync(incomingToken, cancellationToken).ConfigureAwait(false);
        if (!mayFallBack || step.Status != fallBackOn)
        {
            return step;
        }

        current.Dispose();
        current = createFallback();
        return await current.NextTokenAsync(incomingToken, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public byte[]? Wrap(ReadOnlySpan<byte> message, bool encrypt) => current.Wrap(message, encrypt);

    /// <inheritdoc />
    public byte[]? Unwrap(ReadOnlySpan<byte> wrappedMessage) => current.Unwrap(wrappedMessage);

    /// <inheritdoc />
    public void Dispose() => current.Dispose();
}
