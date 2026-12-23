# ADR-1674: Fitness STD-496: HTTP Negotiate that fails after a token was sent closes the connection, as curl 8.24.0 does

- Status: Accepted
- Date: 2026-12-19
- Task: BL-6913
- Decided by Claude under Stewart's delegation.

## Context

The outside fitness review of 2026-12-18 found that against an Apache that answers `Negotiate oQcwBaADCgEC` (an
SPNEGO NegTokenResp with `negState` reject) to a first token, curl 8.24.0 on Linux writes

```
* gss_init_sec_context() failed: An unsupported mechanism was requested. SPNEGO failed to negotiate a mechanism.
* Negotiate failed after a token was sent, closing connection
* shutting down connection #0
```

and the next URL opens connection `#1`, while Curl wrote only the first half of the first line and left
connection `#0` intact (the second URL reused it).

curl 8.24.0's `lib/http_negotiate.c` (read from the 8.24.0 tag on 2026-12-19) explains it. `http_auth_nego_fail` is
called by `Curl_input_negotiate` whenever it fails and the connection's `http_negotiate_state` is not `NONE`, that
is, a token was already sent: it writes `Negotiate failed after a token was sent, closing connection`, sets
`no_reuse`, calls `connclose` and resets the context ("once a token has been sent, the server may regard the
connection itself as authenticated, no matter what it answered"). It is called when

- the challenge carries no token (`Negotiate` alone) and the state is neither `NONE` nor `SUCC`;
- the context's decode of the challenge fails: the GSS-API or SSPI step fails, or the token is not readable.

The code is the same on the SSPI and GSS-API builds, so only the words of the failure line differ by platform. The
Docker image `curlimages/curl:8.24.0` has no GSS-API and the KDC and Apache images of the review are not
available here, so the decision rests on 8.24.0's source and the review's measured lines, not on a fresh recording.

## Decision

- `HttpNegotiateConnectionState` (the state a connection keeps) gains `ClosesConnection` and
  `FailAfterTokenSent(ITransferEvents)`, which writes the closing line, sets the flag and resets the exchange.
  `Reset` leaves the flag alone.
- `HttpAuthRequest.NegotiateConnection` hands that state to the authenticator; the HTTP handler sets it from the
  connection each exchange runs on (`HttpRequestPlan.TakeNegotiateConnectionFrom`).
- `NegotiateHttpAuthenticator.ContinueAuthorizationAsync` (the only call that comes after a token was sent) calls
  `FailAfterTokenSent` after any failed context step and after a challenge token that is the empty message or does
  not decode. A bare `Negotiate` challenge stays with the HTTP handler (`ReadNegotiateChallenge`), which fails it
  with `FailAfterTokenSent` as it reads the header, so the line is written once.
- The HTTP handler's `KeepsAlive` is false for a connection whose state `ClosesConnection`, so `-v` ends with
  `shutting down connection #N`, and the connection is not pooled.
- The GSS-API words of `SecurityContextStatus.NoMechanism` gain MIT's minor message,
  `An unsupported mechanism was requested. SPNEGO failed to negotiate a mechanism. `, and the hand-built context
  answers a rejecting NegTokenResp with `NoMechanism` (it was `Refused`), as MIT's SPNEGO answers `GSS_S_BAD_MECH`.

## Consequences

The platform switch is the `wordsFailuresAsSspi` flag the authenticator already takes, so the Linux branch and the
Windows branch are each pinned on every host (`NegotiateHttpAuthenticatorConnectionClosureTests` and the
`HttpProtocolHandlerTests.NegotiatePersistence` cases). Not done here: the upstream case test4702 (a successful
context whose 401 must not leave a connection reusable by a transfer without credentials) is curl 8.24.0 tying a
connection to the credentials it authenticated (`conn->creds`), a connection-matching change of its own, made since in ADR-1677 (test4702 still fails: curl also closes that connection); and
`Negotiate re-authentication failed, closing connection`, which `Curl_output_negotiate` writes when a new context
fails after a no-persistent-authentication cleanup.
