# ADR-2038: `--delegation policy` falls back to the system GSS-API library when the cache gives no ticket

- Status: Accepted (2026-12-29, BL-7594)
- Decided by Claude under Stewart's delegation.

## Context

ADR-1554's BL-6537 amendment sends an off-Windows `--delegation policy` request to the system GSS-API library when
the hand-built route answers `NoCredentials`. BL-7525 worded an expired ticket-granting ticket and a cache without a
matching one as MIT does, which answers both `GSS_S_FAILURE`, so their status became `Refused` and the fallback
stopped. MIT renews such a ticket from a client keytab: in MIT 1.22.1's `src/lib/gssapi/krb5/acquire_cred.c`
(read, not measured), `scan_ccache` takes the cache's ticket-granting ticket's end time, `kg_cred_time_to_refresh`
is true when that is less than 30 seconds away or past, and `maybe_get_initial_cred` then gets new credentials with
`get_initial_cred` from the client keytab (`KRB5_CLIENT_KTNAME`, else the default client keytab). When that fails
it carries on with the old ticket, which `gss_init_sec_context` refuses.

## Decision

The fallback runs when the hand-built route's first step fails for want of a ticket in the cache
(`HandBuiltKerberosSecurityContext.FoundNoUsableTicket`): `NoCredentials`, `Ticket expired` or
`Matching credential not found`. The statuses and texts of BL-7525 stay. A system step that fails too is worded by
the hand-built route, as on the other requests (ADR-1626).

## Consequences

The system route asks no delegation for `policy` (ADR-0188), so a ticket renewed from a keytab is not delegated,
where curl would delegate it for an ok-as-delegate service ticket. The hand-built route does not read client keytabs.
