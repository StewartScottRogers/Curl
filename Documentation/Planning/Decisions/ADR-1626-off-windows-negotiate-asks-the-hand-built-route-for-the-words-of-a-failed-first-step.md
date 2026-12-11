# ADR-1626: Off Windows, Negotiate asks the hand-built route for the words of a failed first step

- Status: Accepted
- Date: 2026-12-11
- Decided by Claude under Stewart's delegation (BL-6710, STD-452).

## Context

Off Windows, HTTP Negotiate and Kerberos take the system GSS-API context first (ADR-0142, ADR-1554, ADR-1578),
through the BCL's `NegotiateAuthentication`. curl 8.23.0's GSS-API build writes MIT's minor status message in its
`-v` failure line, measured against an MIT KDC and Apache `mod_auth_gssapi`:

- no credential cache: `gss_acquire_cred() failed: No credentials were supplied, or the credentials were
  unavailable or inaccessible. No Kerberos credentials available (default cache: FILE:/tmp/none). `
- an unknown service: `gss_init_sec_context() failed: Server bogus/web.test.local@TEST.LOCAL not found in Kerberos
  database. `

`NegotiateAuthentication` gives a status code only (`UnknownCredentials`, `GenericFailure`), never the minor
message, so Curl printed curl 8.18.0's generic text. The hand-built route (ADR-0142's S+K) knows both facts: the
default cache's name and the KRB-ERROR's server and realm.

## Decision

When the system context's first step fails with no credentials or a refusal, and gives no words of its own, the
router has the hand-built route take the same first step (`FailureMessageProbingSecurityContext`) and keeps that
step's `SecurityContextStep.MechanismMessage` when it failed the same way; the probe is then disposed. The status,
token and every later step stay the system context's. `NegotiateFailureLines` words a step that carries a message
as curl 8.23.0 does; one without keeps curl 8.18.0's text.

## Consequences

- `-v` matches curl 8.23.0 for the two measured failures; others (an expired ticket's `Ticket expired`, a corrupt
  cache's `Bad format in credentials cache`) keep the generic text until measured.
- A failed first step reads the credential cache again, and for a refusal with a ticket-granting ticket makes one
  more TGS request. Nothing is sent to the HTTP server, and the transfer's outcome is unchanged; the probe runs only
  on that failure, where curl itself has just talked to the KDC.
- Windows is unchanged: the SSPI wording ignores the message.
