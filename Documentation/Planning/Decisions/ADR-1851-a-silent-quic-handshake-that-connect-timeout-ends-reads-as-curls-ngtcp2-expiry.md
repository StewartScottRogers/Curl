# ADR-1851: A silent QUIC handshake that --connect-timeout ends reads as curl's ngtcp2 expiry

- Status: Accepted
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7130)
- Relates to: [ADR-1457](ADR-1457-a-cancellation-just-before-the-connect-limit-is-the-limit-passing.md), [ADR-1761](ADR-1761-a-quic-attempt-that-fails-after-the-connect-limit-times-the-connect-out.md)

## Context

curl 8.24.0 for Windows, `--http3-only -sSv` against a UDP socket that never answers, measured on 2026-12-23:

- `-k --connect-timeout 1` (also with `-m 5`, and `--connect-timeout 15` with `-m 30`):
  `* ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT`, `* Connection timeout after 1007 ms`,
  `* Failed to connect to 127.0.0.1:<p> after 1007 ms: Timeout was reached`, `curl: (28) ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT`.
- `-k -m 1`, alone or with `--connect-timeout 5` or `1`: `Connection timed out after 1013 milliseconds`, as a `-v` line and as the error, nothing else.
- `--connect-timeout 0.001`, passing before the handshake: `Connection timeout after 1 ms`, `Failed to connect to ...`, and the timeout as the error.

## Decision

`QuicDialer` writes the same: `--connect-timeout` ending a handshake gives the three lines with the expiry as the error,
`--connect-timeout` spent before one of its attempts starts gives the last two, and `-m` the timeout line alone. A limit the
connector ends before the dialer is reached (`--connect-timeout 0.001`) still writes the timeout line alone (BL-7270). It does so through a
UDP proxy tunnel too, naming the target as its other failure lines do; that case was not measured.

## Consequences

Curl's `%{errormsg}` under `--connect-timeout` is the expiry text, as curl's is.
