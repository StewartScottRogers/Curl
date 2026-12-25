# ADR-1690: Under a certificate check an FTPS data connection resumes only its own control connection's session

- **Status:** Accepted
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7069. It replaces ADR-1682's
"No session is resumed while a check is active" and ADR-1141's port for an FTPS data connection.

## Context

ADR-1682 turned session resumption off for an option group with `--dane`, `--require-sct` or `--mldsa-verify`, because a
resumed handshake carries no certificate to check. FTPS data connections then stopped resuming the control connection's
session (ADR-1468), and a server that requires it, as vsftpd's default `require_ssl_reuse=YES` does, refused them.

Two more things stood in the way. A resumed handshake reported an empty chain, which the checks refuse. And the data
connection is opened by a connector the checks do not wrap, so `--dane` was given no port for it.

## Decision

- **`TlsClientOptions.ResumesOnlyFtpControlSession` replaces `--no-sessionid` under a check.** The hand-built client then
  offers one session only: that of the very connection an FTP data connection names. It knows that connection by the host
  name and both ends' addresses, not by host and port, so another control connection to the same server is never the
  source. A connection that does not know its own local address is not remembered. The run's session cache, which
  `--ssl-sessions` fills, is neither read nor added to. `--no-sessionid` still resumes nothing.
- **A resumed handshake reports the chain of the handshake its session came from.** The checks judge the data connection
  on that chain, again, so it stands on nothing the control connection did not pass. A server that declines the session
  sends its own chain, and that one is judged. A session taken from the cache still reports no chain, which the checks refuse.
- **A control connection that fails its check is closed**, so it never becomes a session source.
- **The check is given the control connection's port for a data connection.** TLSA records name the port the service listens
  on; a passive or active port is chosen per transfer and no record can name it. The host is the one curl verifies the data
  connection against, the control connection's.

Leaving the data connection unchecked because it resumed was the alternative; it would trust the server to have resumed.

## Consequences

- `--require-sct` transfers over explicit and implicit FTPS, with TLS 1.3 and with TLS 1.2, work against vsftpd 3.0.3 with
  `require_ssl_reuse=YES` (measured 2026-12-22, on Windows); under `--no-sessionid` the same server still ends them with exit 18.
- A data connection whose own chain fails a check ends the transfer with exit 60.
- `Curl.Api` sets the option too since ADR-1703, so there as well a data connection resumes only its own control
  connection's session, and no other connection resumes one (BL-7063).
