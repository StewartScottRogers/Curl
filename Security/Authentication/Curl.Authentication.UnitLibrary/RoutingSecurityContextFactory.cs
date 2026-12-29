using Curl.Protocol.Abstractions;

namespace Curl.Authentication;

/// <summary>
/// Chooses the implementation of each exchange by ADR-0142's tables: on Windows the system
/// (SSPI) context for every mechanism and credential, Negotiate never falling back to NTLM
/// (<see cref="SspiNegotiateSecurityContext" />, ADR-0176); elsewhere the hand-built route for
/// NTLM, and for Negotiate and Kerberos the system GSS-API context with the default
/// credentials (except <c>--delegation policy</c>, which only the hand-built route can ask, so it goes there first and
/// to the system GSS-API context only when the hand-built route answers <see cref="SecurityContextStatus.NoCredentials" />, ADR-1554, ADR-1578), falling back to the hand-built route only when it answers
/// <see cref="SecurityContextStatus.NoMechanism" />, and asking the hand-built route for the words of a first step the
/// system context failed (<see cref="FailureMessageProbingSecurityContext" />, ADR-1626).
/// </summary>
/// <param name="isWindows">Whether the running system is Windows (<see cref="OperatingSystem.IsWindows" />).</param>
/// <param name="system">Makes contexts over <c>NegotiateAuthentication</c>.</param>
/// <param name="handBuilt">Makes contexts over the hand-built libraries.</param>
/// <param name="diagnosticLog">Where each route taken, and why, is logged at <c>verbose</c> (BL-923); <see langword="null" /> logs nothing.</param>
/// <param name="hasSystemGssApi">
/// Whether the system's GSS-API library can be loaded (<see cref="SystemGssApiLibrary" />). Without it the hand-built
/// route answers Negotiate and Kerberos by itself, and <c>NegotiateAuthentication</c>, which would fail the transfer
/// with exit 2, is never made (BL-7526).
/// </param>
public sealed class RoutingSecurityContextFactory(
    bool isWindows, ISecurityContextFactory system, ISecurityContextFactory handBuilt, IDiagnosticLog? diagnosticLog = null, bool hasSystemGssApi = true) : ISecurityContextFactory
{
    private readonly AuthDiagnosticLog log = new(diagnosticLog);

    /// <inheritdoc />
    public ISecurityContext Create(SecurityContextRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (isWindows)
        {
            return CreateSspiContext(request);
        }

        if (request.Mechanism == SecurityMechanism.Ntlm)
        {
            log.SecurityContextChosen(request, "hand-built", "curl's own NTLM off Windows");
            return handBuilt.Create(request);
        }

        // curl's GSS-API Negotiate ignores -u's user and password and uses the credential cache.
        SecurityContextRequest cached = request with { UserName = null, Password = null, Domain = null };

        if (!hasSystemGssApi)
        {
            log.SecurityContextChosen(request, "hand-built", "the system has no GSS-API library to load");
            return handBuilt.Create(cached);
        }

        // NegotiateAuthentication cannot ask GSS_C_DELEG_POLICY_FLAG, so the system route would send
        // no delegation for policy; only the hand-built route reads the ticket's ok-as-delegate (ADR-1554).
        // It reads FILE, DIR, KCM and KEYRING caches (ADR-1578); only when it finds no credentials (a cache
        // type only the system library reads, e.g. API or MEMORY) does the system route authenticate,
        // without delegation, as curl does when its GSS-API cannot delegate by policy.
        if (request.Delegation == SecurityDelegation.Policy)
        {
            log.SecurityContextChosen(request, "hand-built, else system GSS-API", "off Windows the system GSS-API cannot ask delegation by policy, falling back when the hand-built route finds no credentials");
            return new FallbackSecurityContext(handBuilt.Create(cached), () => system.Create(cached), SecurityContextStatus.NoCredentials);
        }

        // The hand-built route words a failed first step as MIT does, which the system context cannot (ADR-1626).
        log.SecurityContextChosen(request, "system GSS-API, else hand-built", "off Windows the default credentials, falling back when GSS-API is unsupported");
        ISecurityContext systemWithMessages = new FailureMessageProbingSecurityContext(system.Create(cached), () => handBuilt.Create(cached));
        return new FallbackSecurityContext(systemWithMessages, () => handBuilt.Create(cached), SecurityContextStatus.NoMechanism);
    }

    private ISecurityContext CreateSspiContext(SecurityContextRequest request)
    {
        // curl's spnego_sspi.c reads --delegation: with CURLGSSAPI_DELEGATION_FLAG (always) it asks
        // ISC_REQ_DELEGATE | ISC_REQ_MUTUAL_AUTH, with none or policy neither (BL-6273, ADR-0188).
        // No other SSPI route reads it (krb5_sspi.c, ntlm_sspi.c); SSPI Kerberos keeps the caller's mutual choice.
        log.SecurityContextChosen(request, "system (SSPI)", "Windows, as curl's Schannel build uses SSPI");
        bool isNegotiate = request.Mechanism == SecurityMechanism.Negotiate;
        bool delegates = isNegotiate && request.Delegation == SecurityDelegation.Always;
        bool mutual = isNegotiate ? delegates : request.MutualAuthentication;
        SecurityDelegation delegation = delegates ? SecurityDelegation.Always : SecurityDelegation.None;
        ISecurityContext sspi = system.Create(request with { Delegation = delegation, MutualAuthentication = mutual });
        return isNegotiate ? new SspiNegotiateSecurityContext(sspi) : sspi;
    }
}
