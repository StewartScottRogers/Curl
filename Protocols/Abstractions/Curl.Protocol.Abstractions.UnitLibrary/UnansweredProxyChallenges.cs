namespace Curl.Protocol.Abstractions;

/// <summary>
/// A forward proxy's <c>Proxy-Authenticate</c> challenges whose answering request could not connect, so was never sent, with
/// the proxy that made them: the only one a later request may answer them to (BL-7622).
/// </summary>
/// <param name="Host">The proxy's host.</param>
/// <param name="Port">The proxy's port.</param>
/// <param name="Challenges">The <c>Proxy-Authenticate</c> values.</param>
public sealed record UnansweredProxyChallenges(string Host, int Port, IReadOnlyList<string> Challenges);
