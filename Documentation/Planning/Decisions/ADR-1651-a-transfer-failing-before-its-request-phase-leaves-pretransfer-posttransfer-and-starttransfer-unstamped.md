# ADR-1651: A transfer that fails before its request phase leaves pretransfer, posttransfer and starttransfer unstamped, as curl 8.24.0

- Status: Accepted
- Date: 2026-12-16
- Task: BL-6841 (GF-0142, upstream test1696 and test1698)
- Supersedes: ADR-0075 on the timings of a failed connect
- Decided by Claude under Stewart's delegation.

## Context

ADR-0075 measured curl 8.21.0 stamping `%{time_pretransfer}`, `%{time_posttransfer}` and
`%{time_starttransfer}` at the moment a connect failed, and Curl copied that for HTTP
(`FailedConnectReport`) and for curl's other schemes (`UnphasedTimingsOf`). curl 8.24.0
(`lib/multi.c`, `mstate_enter_completed`: "multi: do not set transfer timers when failing before
DO") stamps them only when the transfer had reached `MSTATE_DO`. Upstream test1698 (connection
refused, exit 7) and test1696 (TLS handshake timeout, exit 28) print all three as `0.000000`, and
the Git for Windows 8.24.0 curl was probed by hand to the same result.

## Decision

A failed connect or TLS handshake leaves the three stamps null, so they print `0.000000`. The
total time, the connect timings the connector recorded and the connection count are unchanged.
`HttpProtocolHandler.FailedConnectReport` and `EndPointReportingProtocolHandler.UnphasedTimingsOf`
pass null for them. A transfer that reached its request phase and failed later keeps its stamps.

## Consequences

ADR-0075's rule that a failed connect ends pretransfer, posttransfer and starttransfer as it fails
no longer holds; the rest of ADR-0075 (the handler takes the timings) stands.
