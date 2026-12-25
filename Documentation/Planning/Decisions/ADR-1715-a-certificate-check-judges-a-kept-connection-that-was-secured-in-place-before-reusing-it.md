# ADR-1715: A certificate check judges a kept connection that was secured in place before reusing it

- **Status:** Accepted
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7062. It closes the gap ADR-1682
listed as "a reused connection that was secured in place (STARTTLS)".

## Context

`--mldsa-verify`, `--require-sct` and `--dane` check a connection when it is connected, when it is upgraded in place, and
when it is reused (ADR-1682). The pool holds an in-place upgraded connection as the plaintext connection it was opened as, so
its reuse reported no certificate and no TLS, and the checks let it pass. An option group with a check could therefore run on
a control connection an earlier `--next` group had secured without one.

Shown by test through the production composition: `--ftp-ssl-control ftp://h/f --next --ftp-ssl-control --mldsa-verify ftp://h/f`
downloaded the file a second time from a server the check refuses. With `--ssl-reqd` the data connection was still refused
with exit 60, but only after the second transfer's commands had gone to the unchecked server.

Only FTP keeps such a connection (ADR-0861). SMTP, IMAP and POP3 close one that `STARTTLS` or `STLS` secured, so each of their
transfers has a handshake of its own, which is checked; a test pins that. LDAP, NATS and XMPP keep no connection between
transfers.

## Decision

- **A connection's session names its in-place upgrade.** `IConnectionSession.TlsUpgrade` gives the TLS connection and the chain
  its handshake reported, or `null` for a session without one. FTP's kept session fills it. A handler that starts keeping
  upgraded connections must fill it too.
- **The checking connector judges that chain before it hands the connection out**, unless these checks already accepted it.
  An empty chain is always put to the checks, never taken as accepted before, so a chain that is not available is refused.
- **A refused connection is closed and the connect is made again**, rather than failing at once. The new connection's handshake is
  checked when it is upgraded, so a server the check refuses still ends the transfer with exit 60, and is sent nothing over TLS.
  Failing at once would also end transfers that were never going to use the kept connection: FTP discards one kept for another
  login or TLS level, and only after the connect.
- **An accepted connection passes its port on**, so its later data connections are checked with the control connection's port
  (ADR-1690).

## Consequences

- A second URL on a connection the same checks accepted is not checked again and opens no new connection.
- A refused reuse costs one more connection to the server before the transfer fails.
