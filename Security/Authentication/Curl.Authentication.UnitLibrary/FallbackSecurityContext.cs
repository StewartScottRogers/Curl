using Curl.Protocol.Abstractions;

namespace Curl.Authentication;

/// <summary>
/// Runs the first step on the primary context, and only when <paramref name="handsOver" /> says so of that
/// step's answer disposes it and runs the whole exchange on the fallback
/// instead. Every later step stays on whichever answered the first. ADR-0142's "G, else S+K"
/// is the system GSS-API context falling back to the hand-built one on
/// <see cref="SecurityContextStatus.NoMechanism" />; ADR-1554's <c>--delegation policy</c> is the
/// hand-built context falling back to the system one when the credential cache gives it no ticket
/// (<see cref="HandBuiltKerberosSecurityContext.FoundNoUsableTicket" />).
/// </summary>
/// <param name="primary">The context that answers the first step.</param>
/// <param name="createFallback">Makes the context that takes over when <paramref name="handsOver" /> says so.</param>
/// <param name="handsOver">Whether the first step's answer hands the exchange to the fallback.</param>
internal sealed class FallbackSecurityContext(ISecurityContext primary, Func<ISecurityContext> createFallback, Func<SecurityContextStep, bool> handsOver) : ISecurityContext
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
        if (!mayFallBack || !handsOver(step))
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
