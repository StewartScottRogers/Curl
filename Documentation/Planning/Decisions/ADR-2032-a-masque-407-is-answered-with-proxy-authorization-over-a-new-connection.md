# ADR-2032: A --masque 407 is answered with Proxy-Authorization over a new connection

- Status: Accepted
- Date: 2026-12-28
- Decided by Claude under Stewart's delegation
- Task: BL-7562

## Context

A login in the `--masque` template went only in `Authorization: Basic` (BL-7199). A proxy that answers 407 with
`Proxy-Authenticate` reads only `Proxy-Authorization` (RFC 9110 section 11.7), so Surl v0.4.0-preview.38 refused the
right login with 407 and Curl ended with exit 7. curl has no `--masque`, so there is nothing to measure against.

## Decision

- The first upgrade is unchanged: the login goes in `Authorization`. The template names the proxy as the server of the
  request, such a server that answers 401 reads that field, and it opens in one round trip as before. It reaches the
  proxy only, which is the party the login is for.
- After a 407 whose `Proxy-Authenticate` offers Basic, the upgrade is sent once more with the login in
  `Proxy-Authorization` alone. A 407 that offers no Basic, a 401, a template without a login and any second refusal
  end with exit 7 and the status.
- The second upgrade always goes over a new connection. A 407 may close the connection or carry a body of any framing;
  a new connection needs neither case handled.

## Consequences

A proxy that answers 407 costs one more TLS handshake for each tunnel. `TftpMasqueRequest`, which `tftp://` through
`-x` uses, sends `Proxy-Authorization` to the proxy `-x` names and is not changed.
