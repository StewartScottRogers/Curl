# ADR-1757: A 401 with the final Negotiate token closes the connection, and `--delegation` is compared

- Status: Accepted
- Date: 2026-12-22
- Task: BL-7076
- Decided by Claude under Stewart's delegation.

## Context

ADR-1677 left two differences from curl 8.24.0. Its `401` that carries the acceptor's final token closes the
connection (upstream test4702), and a connection opened under one `--delegation` level serves no request of another.

Read from the `curl-8_24_0` tag: `lib/vauth/spnego_gssapi.c` returns `CURLE_AUTH_ERROR` when a step leaves no output
token, and `Curl_input_negotiate` then calls `http_auth_nego_fail`. `lib/url.c` compares `gssapi_delegation` for every
connection, under `HAVE_GSSAPI` or `USE_WINDOWS_SSPI`. The delegation rule was measured on the official 8.24.0 Windows
build against a loopback server: `--delegation none` then `--next --delegation always` opens two connections (`1/1/`),
`always` then `always` one (`1/0/`), `policy` then `always` two.

`lib/vauth/spnego_sspi.c` does not check for an empty token there; the failure it would reach on the retried request
was not measured, as that takes a Kerberos realm on Windows.

## Decision

- `NegotiateHttpAuthenticator.ContinueAuthorizationAsync` fails the connection
  (`HttpNegotiateConnectionState.FailAfterTokenSent`) when the step went on or completed with no token, on every
  platform. Closing is what curl's GSS-API build does and never shares an authenticated connection.
- `OptionGroupConnectionSettings` holds the group's `--delegation` level, so the run's pool compares it for every
  connection.

## Consequences

Upstream test4702 passes and is listed in `PassingUpstreamCases.txt`. Curl's SSPI-worded build may differ from curl's
SSPI build in this case. A `407` with a final token was not changed or measured.
