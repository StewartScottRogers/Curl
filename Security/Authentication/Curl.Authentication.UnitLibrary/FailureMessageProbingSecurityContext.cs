using Curl.Protocol.Abstractions;

namespace Curl.Authentication;

/// <summary>
/// Gives a first step the system GSS-API context failed the mechanism's own words for the failure, which the BCL's
/// <c>NegotiateAuthentication</c> does not pass on (STD-452, ADR-1626): when that step answers
/// <see cref="SecurityContextStatus.NoCredentials" /> or <see cref="SecurityContextStatus.Refused" />, the probe (the
/// hand-built route) takes the same first step, and its <see cref="SecurityContextStep.MechanismMessage" /> is kept
/// when it failed the same way, such as MIT's <c>No Kerberos credentials available (default cache: ...)</c> or
/// <c>Server ... not found in Kerberos database</c>; the probe is then disposed. Every other step, and every later
/// step, is the system context's as it stands.
/// </summary>
/// <param name="system">The context that answers every step.</param>
/// <param name="createProbe">Makes the context asked for the words of a failed first step.</param>
internal sealed class FailureMessageProbingSecurityContext(ISecurityContext system, Func<ISecurityContext> createProbe) : ISecurityContext
{
    private bool firstStepTaken;

    /// <inheritdoc />
    public bool IsCompleted => system.IsCompleted;

    /// <inheritdoc />
    public async ValueTask<SecurityContextStep> NextTokenAsync(ReadOnlyMemory<byte> incomingToken, CancellationToken cancellationToken)
    {
        bool isFirstStep = !firstStepTaken;
        firstStepTaken = true;
        SecurityContextStep step = await system.NextTokenAsync(incomingToken, cancellationToken).ConfigureAwait(false);
        return isFirstStep && LacksWords(step) ? await WithProbedWordsAsync(step, incomingToken, cancellationToken).ConfigureAwait(false) : step;
    }

    /// <inheritdoc />
    public byte[]? Wrap(ReadOnlySpan<byte> message, bool encrypt) => system.Wrap(message, encrypt);

    /// <inheritdoc />
    public byte[]? Unwrap(ReadOnlySpan<byte> wrappedMessage) => system.Unwrap(wrappedMessage);

    /// <inheritdoc />
    public void Dispose() => system.Dispose();

    private static bool LacksWords(SecurityContextStep step) =>
        step is { Status: SecurityContextStatus.NoCredentials or SecurityContextStatus.Refused, MechanismMessage: null };

    private async ValueTask<SecurityContextStep> WithProbedWordsAsync(SecurityContextStep failed, ReadOnlyMemory<byte> incomingToken, CancellationToken cancellationToken)
    {
        using ISecurityContext probe = createProbe();
        SecurityContextStep probed = await probe.NextTokenAsync(incomingToken, cancellationToken).ConfigureAwait(false);
        return probed.Status == failed.Status ? failed with { MechanismMessage = probed.MechanismMessage } : failed;
    }
}
