---
id: BL-7119
title: Match curl's exit code when --connect-timeout ends an HTTP/3-only dial to a closed port on Windows
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicHandshakeFailure.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-23
---
# BL-7119 — Match curl's exit code when --connect-timeout ends an HTTP/3-only dial to a closed port on Windows

## Goal

On Windows, `--http3-only --connect-timeout 1` to a closed UDP port ends as curl 8.24.0 ends it.

## Context

Seen while measuring BL-7107. On Windows, `--connect-timeout 1 --http3-only` to a closed UDP port on the loopback: curl 8.24.0 (curl.se build, ngtcp2 and LibreSSL) exits 28 after about 3 s; Curl exits 56 after about 0.4 s. The cause was not looked into, and neither the exact text nor other timeouts were compared.

## Acceptance criteria

- [x] The exit code and stderr of both are measured with and without `--connect-timeout`, on Windows and Linux, and recorded in the notes.
- [x] Curl gives curl 8.24.0's exit code and text for each, pinned by a unit test in `Curl.Networking.UnitTests`, or an ADR says why not.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Fixed in the commit titled `fix(http3): BL-7119 time a connect out when its attempt fails after the limit`. ADR-1761 holds the decision.

Cause: curl for Windows takes about 3 s to load the Windows certificate stores before it reads the socket, so by the time it sees the reset a
1 s limit has passed. With `-k` or `--cacert` it loads none and exits 56 after 1 or 2 ms.

`-q -sS -v --http3-only [option] https://127.0.0.1:9/`, nothing listening; curl 8.24.0 (Windows: LibreSSL; Linux: OpenSSL 4.1.1):

| Option | curl, Windows | Curl, Windows | curl and Curl, Linux, all with `-k` |
|---|---|---|---|
| none | 56 after about 3 s | 56 after 0.2 s | 7 |
| `--connect-timeout 1` | 28 after about 3 s | 56 after 0.2 s | 7 |
| `-k --connect-timeout 1` | 56 after 1 ms | 56 after 0.1 s | 7 |
| `-m 1` | 28 after about 3 s | 56 after 0.3 s | not run |

- 56: `curl: (56) Failed to connect to 127.0.0.1:9 after N ms: Failure when receiving data from the peer`, both.
- 7: `curl: (7) Failed to connect to 127.0.0.1:9 after N ms: Could not connect to server`, both.
- 28: `curl: (28) QUIC: recvfrom() unexpectedly returned -1 (errno=10054; Connection was reset)`; on Linux, with a limit of 1 to 5 ms,
  `curl: (28) QUIC: connection to 127.0.0.1 port 9 refused`. Curl gives
  these texts when it notices the failure after the limit but before its own handshake timer fires: 3 of 48 runs on Windows with limits of 0.02 to
  0.3 s. In 33 the timer came first (`curl: (28) Connection timeout after N ms`, see BL-7130), and in 12, at 0.2 and 0.3 s, it was exit 56. On Linux,
  60 runs of 0.001 to 1 s never gave the new text: 28 up to 0.1 s (the timer's or `Resolving timed out`), 7 at 1 s. curl gave 7 from 0.005 s on.

So `--connect-timeout 1` to a closed port on Windows still ends in 56, on purpose: Curl notices the reset within the limit. ADR-1761 says why.
A server that never answers and a rejected certificate also differ in text; those are BL-7130 and BL-7129.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 12362ca3 74ab4133 c271975f.
- 2026-12-23: Doing -> Done. CI run 51272434169 passed on Windows, Linux and quality; macOS tests are skipped
