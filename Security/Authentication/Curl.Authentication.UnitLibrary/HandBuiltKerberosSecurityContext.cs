using Curl.Kerberos;
using Curl.Protocol.Abstractions;

namespace Curl.Authentication;

/// <summary>
/// The hand-built Negotiate and Kerberos route of ADR-0142 (S+K): the first step gets a
/// service ticket and makes the GSS-API Kerberos initial token, wrapped for Negotiate in a
/// SPNEGO NegTokenInit offering Kerberos V5 alone, as MIT's library does; the second reads
/// the acceptor's AP-REP, from inside a NegTokenResp for Negotiate, and completes the context.
/// The credential cache is always the one used: curl's GSS-API Negotiate ignores
/// <c>-u</c>'s password off Windows. <c>--delegation</c> forwards the ticket-granting ticket
/// in the initial token, as MIT's <c>gss_init_sec_context</c> does.
/// </summary>
/// <param name="request">The mechanism, <see cref="SecurityMechanism.Negotiate" /> or <see cref="SecurityMechanism.Kerberos" />, and the acceptor.</param>
/// <param name="tickets">Gets the service ticket.</param>
/// <param name="timeProvider">Gives the authenticator's time.</param>
/// <param name="randomSource">Gives the subkey, sequence number and confounders.</param>
internal sealed class HandBuiltKerberosSecurityContext(
    SecurityContextRequest request,
    KerberosServiceTicketSource tickets,
    TimeProvider timeProvider,
    IKerberosRandomSource randomSource) : ISecurityContext
{
    private const string CachedTicketExpiredMessage = "Ticket expired";
    private const string NoMatchingCredentialMessage = "Matching credential not found";

    private KerberosCredential? serviceTicket;
    private KerberosCredential? forwardedTicketGrantingTicket;
    private KerberosGssContext? gss;

    /// <inheritdoc />
    public bool IsCompleted => gss?.IsCompleted == true;

    /// <inheritdoc />
    public async ValueTask<SecurityContextStep> NextTokenAsync(ReadOnlyMemory<byte> incomingToken, CancellationToken cancellationToken) =>
        gss is null
            ? await InitialStepAsync(cancellationToken).ConfigureAwait(false)
            : ReplyStep(gss, incomingToken);

    /// <inheritdoc />
    public byte[]? Wrap(ReadOnlySpan<byte> message, bool encrypt) => Established().Wrap(message, encrypt);

    /// <inheritdoc />
    public byte[]? Unwrap(ReadOnlySpan<byte> wrappedMessage)
    {
        KerberosGssContext context = Established();
        try
        {
            return context.Unwrap(wrappedMessage).Message;
        }
        catch (KerberosGssException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        gss?.Dispose();
        forwardedTicketGrantingTicket?.Dispose();
        serviceTicket?.Dispose();
    }

    /// <summary>
    /// Whether <paramref name="step" />, a first step of this context, failed for want of a ticket in the credential
    /// cache: an unusable or empty cache, an expired ticket-granting ticket, or none that matches. The system GSS-API
    /// library may still authenticate, reading another cache type or renewing from a client keytab (ADR-2038).
    /// </summary>
    /// <param name="step">The first step's answer.</param>
    /// <returns><see langword="true" /> when the system library should be tried.</returns>
    public static bool FoundNoUsableTicket(SecurityContextStep step) =>
        step.Status == SecurityContextStatus.NoCredentials
        || step.MechanismMessage == CachedTicketExpiredMessage
        || step.MechanismMessage?.StartsWith(NoMatchingCredentialMessage, StringComparison.Ordinal) == true;

    private static SecurityContextStep Failure(SecurityContextStatus status) => new(status, []);

    private KerberosGssContext Established() =>
        gss is { IsCompleted: true } context ? context : throw new InvalidOperationException("The security context is not established.");

    /// <summary>
    /// Gets MIT's minor message for a credential cache that cannot be used, as curl 8.24.0's <c>gss_acquire_cred</c>
    /// line shows it (measured with MIT 1.22.3, STD-452 and STD-552): a missing cache or an unknown type names the
    /// default cache, a KCM daemon that cannot be reached says so, and a file that cannot be parsed names the file.
    /// <see langword="null" /> for any other failure, or when the cache's name cannot be made.
    /// </summary>
    private string? UnusableCacheMessage(KerberosFileException failure) => failure.Error switch
    {
        KerberosFileError.NotFound or KerberosFileError.UnsupportedType => DefaultCacheMessage(),
        KerberosFileError.KcmNotRunning => "No Kerberos credentials available: No KCM server found",
        _ => CacheFileMessage(failure),
    };

    private string? DefaultCacheMessage()
    {
        try
        {
            return $"No Kerberos credentials available (default cache: {tickets.DefaultCacheName()})";
        }
        catch (KerberosFileException)
        {
            return null;
        }
    }

    private static string? CacheFileMessage(KerberosFileException failure)
    {
        if (failure.FilePath is not { } path)
        {
            return null;
        }

        string fault = failure.Error switch
        {
            KerberosFileError.UnknownVersion => "Unsupported credentials cache format version number",
            KerberosFileError.EndOfCache => "End of credential cache reached",
            KerberosFileError.AccessDenied => "Credentials cache permissions incorrect",
            _ => "Bad format in credentials cache",
        };
        return $"No Kerberos credentials available: {fault} (filename: {path})";
    }

    /// <summary>
    /// Gets MIT's message for a ticket that could not be got, as curl's <c>gss_init_sec_context</c> line shows it: the
    /// principal a KDC does not know (curl 8.23.0, STD-452), or why the cache gives no ticket-granting ticket (curl
    /// 8.24.0, BL-7525); <see langword="null" /> for any other refusal.
    /// </summary>
    private string? KdcFailureMessage(KerberosKdcException failure) => failure.Error switch
    {
        KerberosKdcError.ServerPrincipalUnknown => $"Server {failure.ServerPrincipal} not found in Kerberos database",
        KerberosKdcError.CredentialCacheEmpty => NegotiateFailureLines.GssApiEmptyCacheMessage,
        KerberosKdcError.CachedTicketExpired => CachedTicketExpiredMessage,
        KerberosKdcError.NoCredentials => NoMatchingCredentialMessage + tickets.DefaultCacheFileNote(),
        _ => null,
    };

    // MIT answers only an empty cache with GSS_S_NO_CRED; a cache with no matching ticket, or an old one, is
    // GSS_S_FAILURE, as the system context reports it, so its words are matched to it (BL-7525).
    private static SecurityContextStatus StatusOf(KerberosKdcError error) =>
        error is KerberosKdcError.TicketExpired or KerberosKdcError.CredentialCacheEmpty
            ? SecurityContextStatus.NoCredentials
            : SecurityContextStatus.Refused;

    private SecurityContextStep ReplyStep(KerberosGssContext context, ReadOnlyMemory<byte> incomingToken)
    {
        try
        {
            return ReplyToAcceptorsToken(context, incomingToken);
        }
        catch (SpnegoTokenException)
        {
            return Failure(SecurityContextStatus.MalformedToken);
        }
        catch (KerberosGssException failure)
        {
            return Failure(failure.Error == KerberosGssError.MalformedToken ? SecurityContextStatus.MalformedToken : SecurityContextStatus.Refused);
        }
    }

    /// <summary>
    /// Steps <paramref name="context" /> with the Kerberos token inside the acceptor's NegTokenResp
    /// (its <c>responseToken</c>), or with <paramref name="incomingToken" /> itself when the mechanism
    /// is not Negotiate. A rejecting NegTokenResp is <see cref="SecurityContextStatus.NoMechanism" />, as
    /// MIT's SPNEGO answers it with <c>GSS_S_BAD_MECH</c>, "SPNEGO failed to negotiate a mechanism"
    /// (curl 8.24.0, STD-496); one with no <c>responseToken</c> is <see cref="SecurityContextStatus.Refused" />.
    /// </summary>
    private SecurityContextStep ReplyToAcceptorsToken(KerberosGssContext context, ReadOnlyMemory<byte> incomingToken)
    {
        SpnegoNegotiationResponse? response = DecodeResponse(incomingToken);
        if (response is { State: SpnegoNegotiationState.Reject })
        {
            return Failure(SecurityContextStatus.NoMechanism);
        }

        if (MechanismTokenOf(response, incomingToken) is not { } token)
        {
            return Failure(SecurityContextStatus.Refused);
        }

        context.NextToken(token.Span);
        return new SecurityContextStep(SecurityContextStatus.Completed, []);
    }

    /// <summary>Decodes the NegTokenResp of a Negotiate exchange; <see langword="null" /> for any other mechanism, whose token is the mechanism's own.</summary>
    private SpnegoNegotiationResponse? DecodeResponse(ReadOnlyMemory<byte> incomingToken) =>
        request.Mechanism == SecurityMechanism.Negotiate ? SpnegoNegotiationResponse.Decode(incomingToken) : null;

    /// <summary>Gets the token to step the context with: the NegTokenResp's <c>responseToken</c>, or <paramref name="incomingToken" /> when there is no response to decode.</summary>
    private static ReadOnlyMemory<byte>? MechanismTokenOf(SpnegoNegotiationResponse? response, ReadOnlyMemory<byte> incomingToken) =>
        response is null ? incomingToken : response.ResponseToken;

    private static KerberosDelegation DelegationOf(SecurityDelegation delegation) => delegation switch
    {
        SecurityDelegation.Always => KerberosDelegation.Always,
        SecurityDelegation.Policy => KerberosDelegation.Policy,
        _ => KerberosDelegation.None,
    };

    /// <summary>
    /// Gets the forwarded ticket-granting ticket when the context will delegate: always for
    /// <see cref="SecurityDelegation.Always" />, and for <see cref="SecurityDelegation.Policy" />
    /// only with an ok-as-delegate service ticket, so no KDC exchange is spent otherwise.
    /// Any failure, a ticket-granting ticket that is not forwardable among them, gives
    /// <see langword="null" /> and so no delegation, as MIT's <c>gss_init_sec_context</c> drops
    /// the delegation flag when <c>krb5_fwd_tgt_creds</c> fails (ADR-0210).
    /// </summary>
    private async Task<KerberosCredential?> ForwardedTicketGrantingTicketAsync(KerberosCredential ticket, CancellationToken cancellationToken)
    {
        bool delegates = request.Delegation == SecurityDelegation.Always
            || (request.Delegation == SecurityDelegation.Policy && ticket.Flags.HasFlag(KerberosTicketFlags.OkAsDelegate));
        if (!delegates)
        {
            return null;
        }

        try
        {
            return await tickets.GetForwardedTicketGrantingTicketAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception failure) when (failure is KerberosKdcException or KerberosFileException or KerberosConfigurationException or KerberosCryptographyException)
        {
            return null;
        }
    }

    /// <summary>
    /// Gets the service ticket and makes the initial token. The channel bindings come first,
    /// before any credential is looked at, so a server certificate whose signature names no hash
    /// fails the transfer (<see cref="HttpAuthenticationFailedException" />, exit 91) even
    /// without a ticket, as curl 8.18.0 with MIT was measured doing (BL-965).
    /// </summary>
    private async ValueTask<SecurityContextStep> InitialStepAsync(CancellationToken cancellationToken)
    {
        byte[]? channelBindings = TlsServerEndPointChannelBindings.Of(request.ServerCertificate);
        try
        {
            serviceTicket = await tickets.GetAsync(request.ServiceName, request.HostName, cancellationToken).ConfigureAwait(false);
            forwardedTicketGrantingTicket = await ForwardedTicketGrantingTicketAsync(serviceTicket, cancellationToken).ConfigureAwait(false);
            KerberosGssContextOptions options = new()
            {
                RequestedFlags = KerberosGssFlags.ReplayDetection | (request.MutualAuthentication ? KerberosGssFlags.MutualAuthentication : KerberosGssFlags.None),
                Delegation = DelegationOf(request.Delegation),
                ForwardedTicketGrantingTicket = forwardedTicketGrantingTicket,
                ChannelBindings = channelBindings,
            };
            gss = new KerberosGssContext(serviceTicket, options, timeProvider, randomSource);
        }
        catch (KerberosFileException failure)
        {
            return Failure(SecurityContextStatus.NoCredentials) with { MechanismMessage = UnusableCacheMessage(failure) };
        }
        catch (KerberosKdcException failure)
        {
            return Failure(StatusOf(failure.Error)) with { MechanismMessage = KdcFailureMessage(failure) };
        }
        catch (Exception failure) when (failure is KerberosConfigurationException or KerberosCryptographyException)
        {
            return Failure(SecurityContextStatus.Refused);
        }

        byte[] token = gss.NextToken([]);
        return new SecurityContextStep(
            SecurityContextStatus.ContinueNeeded,
            request.Mechanism == SecurityMechanism.Negotiate ? SpnegoInitialToken.Encode(SpnegoMechanism.MitKerberosMechanismTypes, token) : token);
    }
}
