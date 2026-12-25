# ADR-1668: -v writes no `using HTTP/1.x` or `allocate connect buffer` line, and a failed head, connect timeout or resent CONNECT ends with curl 8.24.0's own lines

Status: Accepted. Decided by Claude under Stewart's delegation (BL-6907; fitness findings STD-487, STD-488, STD-492, STD-494). Supersedes the `allocate connect buffer` part of ADR-0342 and the `using HTTP/1.x` line of earlier -v tasks.

## Context

Measured with `curlimages/curl:8.24.0` against loopback mocks:

- A new HTTP/1.x connection, a WebSocket upgrade and a DoH exchange write no `using HTTP/1.x` line. Only `using HTTP/2` and `using HTTP/3` remain.
- A head line starting with a carriage return writes `* Invalid header termination` before `* closing connection #0`.
- A connect timeout writes `Connection timeout after N ms`, then `Failed to connect to <names> after N ms: Timeout was reached` (names as for any failed connect, `over proxy` through a proxy); with `-m` only the max-time text is written.
- HTTP/0.9 bytes refused write `Received HTTP/0.9 when not allowed` once, before the bytes.
- `-p` CONNECT writes no `allocate connect buffer` line in either TLS build.
- A CONNECT resent on a connection the proxy closed after a 407 ends `Proxy CONNECT aborted` (exit 56), not `Recv failure`.

## Decision

Curl writes exactly those lines. `HttpProxyTunnelOptions.MatchesSchannelBuild`, used only for the buffer line, is removed. `HttpProxyTunnel.ReadReplyAsync` takes whether the CONNECT is resent on the same connection. The multi-state trace treats the request as the end of the connect groups when no `using HTTP/` line comes.

## Consequences

Tests that pinned the old lines are updated to the measured text.
