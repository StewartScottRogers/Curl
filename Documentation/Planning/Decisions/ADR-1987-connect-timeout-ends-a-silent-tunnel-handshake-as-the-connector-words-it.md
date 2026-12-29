# ADR-1987: `--connect-timeout` ends a silent tunnel handshake as the connector words it

Decided by Claude under Stewart's delegation, 2026-12-26 (BL-7422). Superseded by ADR-2039.

## Context

A direct HTTP/3 connect that `--connect-timeout` ends is exit 28. Inside a CONNECT-UDP tunnel curl 8.24.0 ends it with
exit 55 and ngtcp2's handshake expiry (ADR-1986). `QuicDialer` did so, but the HTTP handler's own connect deadline falls
at the same instant and replaced every connector result but an exit 28 one.

## Decision

`HttpTransferDeadline` also keeps a connector result of exit 55 whose message is
`ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT`. A connector gives that pair only inside a tunnel: a
direct connect words ngtcp2's own timeout by its `Failed to connect to` line, and ends at a connect limit with exit 28.
The message is matched rather than a new member on `ConnectResult`, which every protocol would carry for this one case.

## Consequences

The built Curl ends the silent tunnel as curl does. A connector that does not finish within the deadline's 100 ms unwind
grace is still reported as exit 28. This closes the difference ADR-1986 names.
