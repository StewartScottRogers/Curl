using Curl.Protocol.Abstractions;

namespace Curl.Authentication;

/// <summary>
/// Chooses the implementation of each exchange by ADR-0142's tables: on Windows the system
/// (SSPI) context for every mechanism and credential, Negotiate never falling back to NTLM
/// (<see cref="SspiNegotiateSecurityContext" />, ADR-0176); elsewhere the hand-built route for
/// NTLM, and for Negotiate and Kerberos the system GSS-API context with the default
/// credentials (except <c>--delegation policy</c>, which only the hand-built route can ask, ADR-1554), falling back to the hand-built route only when it answers
/// <see cref="SecurityContextStatus.NoMechanism" />.
/// </summary>
/// <param name="isWindows">Whether the running system is Windows (<see cref="OperatingSystem.IsWindows" />).</param>
/// <param name="system">Makes contexts over <c>NegotiateAuthentication</c>.</param>
/// <param name="handBuilt">Makes contexts over the hand-built libraries.</param>
/// <param name="diagnosticLog">Where each route taken, and why, is logged at <c>verbose</c> (BL-923); <see langword="null" /> logs nothing.</param>
public sealed class RoutingSecurityContextFactory(bool isWindows, ISecurityContextFactory system, ISecurityContextFactory handBuilt, IDiagnosticLog? diagnosticLog = null) : ISecurityContextFactory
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

        // NegotiateAuthentication cannot ask GSS_C_DELEG_POLICY_FLAG, so the system route would send
        // no delegation for policy; only the hand-built route reads the ticket's ok-as-delegate (ADR-1554).
        if (request.Delegation == SecurityDelegation.Policy)
        {
            log.SecurityContextChosen(request, "hand-built", "off Windows the system GSS-API cannot ask delegation by policy");
            return handBuilt.Create(request with { UserName = null, Password = null, Domain = null });
        }

        // curl's GSS-API Negotiate ignores -u's user and password and uses the credential cache.
        SecurityContextRequest cached = request with { UserName = null, Password = null, Domain = null };
        log.SecurityContextChosen(request, "system GSS-API, else hand-built", "off Windows the default credentials, falling back when GSS-API is unsupported");
        return new FallbackSecurityContext(system.Create(cached), () => handBuilt.Create(cached));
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
