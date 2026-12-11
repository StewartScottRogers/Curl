namespace Curl.Protocol.Abstractions;

/// <summary>The outcome of one <see cref="ISecurityContext.NextTokenAsync" /> step: its status and the token to send.</summary>
/// <param name="Status">What the step came to.</param>
/// <param name="Token">The token to send to the peer; empty when there is none, and always empty for a failure.</param>
public readonly record struct SecurityContextStep(SecurityContextStatus Status, byte[] Token)
{
    /// <summary>
    /// Gets, for a failed step, the mechanism's own words for why it failed, as MIT Kerberos's minor status
    /// message gives them without a final full stop, such as <c>No Kerberos credentials available (default cache:
    /// FILE:/tmp/krb5cc_1000)</c>; <see langword="null" /> when the mechanism gave none (STD-452).
    /// </summary>
    public string? MechanismMessage { get; init; }
}
