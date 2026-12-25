# ADR-1761: A QUIC attempt that fails after the connect limit times the connect out

- Status: Accepted
- Date: 2026-12-22
- Decision: Decided by Claude under Stewart's delegation (BL-7119)
- Relates to: [ADR-0144](ADR-0144-http-3-is-hand-built-over-a-hand-built-quic-and-http3-races-tcp-as-curls-ngtcp2-build-does.md), [ADR-1457](ADR-1457-a-cancellation-just-before-the-connect-limit-is-the-limit-passing.md)

## Context

`--http3-only --connect-timeout 1` to a closed UDP port on Windows gave exit 28 from curl 8.24.0 and exit 56 from Curl. Measured on
2026-12-22 on the loopback:

| Command | curl on Windows | curl on Linux (with `-k`, but for the last row) |
|---|---|---|
| no limit | 56 after about 3 s | 7 at once |
| `--connect-timeout 1` | 28 after about 3 s | 7 at once |
| `-m 1` | 28 after about 3 s | not run |
| `--connect-timeout 5` | 56 after about 3 s | not run |
| `--connect-timeout 1` with `-k` or `--cacert` | 56 after 1 or 2 ms | not run |
| `--connect-timeout 0.001` to `0.005` | with `-k` and `0.005`: 56 | 28 |

curl for Windows spends about 3 s loading the Windows certificate stores before it reads the socket. The reset has long arrived, but the
limit has passed too. `-k` and `--cacert` load no store. After the limit curl writes, under `-v`:

```
* QUIC: recvfrom() unexpectedly returned -1 (errno=10054; Connection was reset)
* QUIC connect to 127.0.0.1 port 9 failed: Failure when receiving data from the peer
* Connection timeout after 2684 ms
* Failed to connect to 127.0.0.1:9 after 2684 ms: Timeout was reached
curl: (28) QUIC: recvfrom() unexpectedly returned -1 (errno=10054; Connection was reset)
```

A certificate rejected after the limit gives the same lines without the first, and `curl: (28) Connection timeout after 2894 ms`. No further
address is tried.

## Decision

- `QuicDialer` compares the time an attempt failed with the connect limit, and past it ends the connect with exit 28 and these lines.
- Curl does not wait to imitate the time curl takes to load the stores.

## Consequences

- Curl notices the reset in a fraction of a second, so `--connect-timeout 1` to a closed port on Windows still ends with exit 56, as curl
  itself does with `-k` or `--cacert`. A script that relies on 28 there relies on how slowly curl starts.
- An attempt whose failure Curl notices after the limit gives curl's exit code and text. That window is narrow, because Curl also runs a timer
  for the limit during the handshake, and the timer usually ends the connect first, with the lines of ADR-1851. Before ADR-1851 it wrote
  `Connection timeout after N ms` alone, and on
  Windows 3 of 48 runs with limits of 0.02 to 0.3 s gave curl's text, 33 gave the timer's and 12, at 0.2 and 0.3 s, exit 56.
