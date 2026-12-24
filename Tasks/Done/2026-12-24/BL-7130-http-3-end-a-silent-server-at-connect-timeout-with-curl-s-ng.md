---
id: BL-7130
title: HTTP/3: end a silent server at --connect-timeout with curl's ngtcp2 text and Failed to connect line
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-24
---
# BL-7130 — HTTP/3: end a silent server at --connect-timeout with curl's ngtcp2 text and Failed to connect line

## Goal

An HTTP/3 connect to a server that never answers ends at `--connect-timeout` with the lines and error curl 8.24.0 prints.

## Context

Found while measuring BL-7119, against a UDP socket that never answers, `--http3-only --connect-timeout 1` on Windows, three runs alike:

- curl 8.24.0: `* ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT`, `* Connection timeout after 1001 ms`,
  `* Failed to connect to 127.0.0.1:<p> after 1001 ms: Timeout was reached`, `curl: (28) ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT`.
- Curl: `* Connection timeout after 1002 ms`, `curl: (28) Connection timeout after 1002 ms`.

With `-m 1` curl prints `Connection timed out after 1009 milliseconds` alone, as Curl's `-m` text already reads. On Linux, with limits of 1 to 5 ms, curl
printed the ngtcp2 text in 71 of 73 such timeouts. The same timer also ends a connect to a closed port when the limit is
shorter than Curl's start (BL-7119). See `QuicDialer.TimedOut`, ADR-1457 and ADR-1761.

## Acceptance criteria

- [x] `--http3-only --connect-timeout` against a silent server gives curl 8.24.0's `-v` lines and error, pinned by a unit test, and `-m` keeps its own.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Done in the fix(quic) commit for BL-7130 (ADR-1851). Cause: `QuicDialer` wrote only the timeout line for any timed-out handshake. curl 8.24.0 measured on Windows 2026-12-23; -m keeps its single line. Networking 6679 and Console 3965 fast tests pass, 0 failing quality members. Follow-ups BL-7278, BL-7279, BL-7280.

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: cda45441 c271975f.
- 2026-12-24: Doing -> Done. CI run 51534295937 passed
