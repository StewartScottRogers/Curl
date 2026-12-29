# ADR-1986: A QUIC failure inside a CONNECT-UDP tunnel is worded by itself

Decided by Claude under Stewart's delegation, 2026-12-26 (BL-7394). Superseded in part by ADR-2039 (a silent tunnel under
`--connect-timeout`).

## Context

Curl worded an HTTP/3 connect that failed inside a CONNECT-UDP tunnel as one to an address, with `QUIC connect to` and
`Failed to connect to` lines. Measured with curl 8.24.0's Windows build through a loopback proxy whose tunnel works
(2026-12-26), curl writes neither line there:

| The tunnel | Exit | curl's error |
| --- | --- | --- |
| server certificate refused | 60 | `SSL peer certificate or SSH remote key was not OK`, no reason line under `-v` |
| reset after a capsule | 56 | `Recv failure: Connection was reset` |
| reset right after the 101, the send failing first | 55 | `Send failure: Connection was aborted` |
| a capsule of type 33 | 56 | `Failure when receiving data from the peer` |
| silent, with or without `--connect-timeout` or `-m 20` | 55 | `ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT` |
| silent, `-m 5` | 28 | `Connection timed out after N milliseconds` |
| closed cleanly (FIN) | 55 | the handshake expiry, after 10 seconds |

## Decision

`QuicDialer` words a failure inside a tunnel by the failure's own message, or the exit code's words where it has none, as
the table gives. `--masque`'s tunnel, an extension, is worded the same way. A tunnel closed cleanly stays exit 56
`Recv failure:`, at once: curl's wait is a defect (`Documentation/Known-Upstream-Curl-Defects.md`).

## Consequences

The reset and abort wording off Windows is the platform's own words for the socket error, not measured there.

Under `--connect-timeout` the built Curl still ends the silent tunnel with exit 28: the HTTP handler's own connect deadline
falls at the same instant and replaces the dialer's exit 55 (BL-7422).
