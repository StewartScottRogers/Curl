# ADR-1517: The `-Z --fail-early` abort leaves a connecting transfer alone

- Status: Accepted
- Date: 2026-11-29
- Task: BL-6167
- Decided by Claude under Stewart's delegation

## Context

Curl cancelled every running transfer a second after the first failure under `-Z --fail-early` (CGR-294).
curl 8.22.0 (Schannel, Windows), measured 2026-11-29 with the first transfer refused and the second held by a
loopback server:

| Second transfer at the abort | curl reports |
| --- | --- |
| TCP connect pending, refused 2 s later | 7, its own |
| TLS handshake stalled (`-m 5`) | 28, its own |
| SOCKS5 handshake stalled (`-m 5`) | 28, its own |
| TLS handshake completing after 3 s | 42, as it completes |
| HTTP response awaited | 42 at 1 s |
| FTP greeting awaited | 42 at 1 s |
| Proxy `CONNECT` reply awaited | 42 at 1 s |

A transfer connecting beside one that is aborted still ends with its own result.

## Decision

1. Each performed `-Z` transfer has its own abort (`ParallelTransferAbort`) following the run's. It is held off
   while the transfer connects and applied as soon as it has connected.
2. The runner learns this from the transfer's events (`ConnectWatchingTransferEvents`): connecting starts at a
   `  Trying ` information line, which every TCP, Unix socket and QUIC connect reports, and ends at a connection
   opened (reported after TLS and any SOCKS handshake) or reused, a request head (a proxy `CONNECT` included) or
   data. No engine or networking change is needed. A name still being resolved has no such line, so it is aborted
   as before; this was not measured.
3. A transfer ending while still connecting is reported with its own result at once, not as aborted.
4. `ParallelTransferMulti` ends only the aborted attempts when the multi handle's perform throws their
   cancellation, and performs again for the rest.
5. The abort delay stays one second.

## Consequences

Aborted transfers' reports are still written at the end of the run in command-line order (ADR-0127), so a
connecting transfer that fails later is now reported before them, where curl 8.22.0 writes them in completion
order. That order is left to a task of its own.
