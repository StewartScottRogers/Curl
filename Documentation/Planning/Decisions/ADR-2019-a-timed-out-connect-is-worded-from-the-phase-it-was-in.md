# ADR-2019: A timed-out connect is worded from the phase it was in

- Status: Accepted
- Date: 2026-12-28
- Decided by Claude under Stewart's delegation
- Task: BL-7551

## Context

curl words a connect that a time limit ends by what it was waiting for: `Resolving timed out after N milliseconds`,
`Connection timeout after N ms` for a pending TCP connect under `--connect-timeout`, `Proxy CONNECT aborted due to
timeout`, else `Connection timed out after N milliseconds`.

The HTTP handler learned what the connect was waiting for only from the cancelled connector's exception, and gave it
100 ms of real time to throw it. On a slow computer the connector answered later, and a timed-out TLS handshake got the
words of a pending TCP connect. N was read after that wait too, and so was which of two limits had passed.

## Decision

- The connector tells `ConnectTarget.PhaseProgress` each phase as the connect enters it. The HTTP handler sets one on
  every connect it limits.
- When a limit passes, the handler words the failure at once, from the limit that ran out first, the phase and the time
  on the transfer's clock. What the connector answers afterwards does not change these words, unless it returns its own
  timed-out result, which it has reported already (ADR-1460).
- The 100 ms wait stays, on the transfer's `TimeProvider`, for what only the ended connect can give: that own result,
  the name lookup time and the connection number. A connector that never answers costs those and 100 ms, nothing else.

## Consequences

- A connector that tells no phase is taken to be dialling.
- `MaxTimeWatchdog` keeps its 3 s on the system's clock (ADR-1807): it bounds how long any handler may be stuck.
