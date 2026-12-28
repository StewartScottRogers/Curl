---
id: BL-7422
title: End a silent handshake in a CONNECT-UDP tunnel with exit 55 under --connect-timeout
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpTransferDeadline.cs]
requirement: none
created: 2026-12-26
completed: 2026-12-27
---
# BL-7422 — End a silent handshake in a CONNECT-UDP tunnel with exit 55 under --connect-timeout

## Goal

Through a CONNECT-UDP tunnel that stays silent, `--connect-timeout` ends with exit 55 and ngtcp2's handshake expiry, as curl does.

## Context

Measured beside BL-7394 (ADR-1986), 2026-12-26, curl 8.24.0 on Windows against a silent loopback proxy, `--http3-only --connect-timeout 3 -x http://127.0.0.1:P`: curl exits 55 `ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT`. The built Curl writes that `-v` line, then exits 28 `Connection timeout after 3017 ms` (3 runs of 3). By reading, `QuicDialer` returns exit 55 at the limit and the HTTP handler's own connect deadline, in `HttpTransferDeadline`, replaces it because it replaces every result but an exit 28 one.

## Acceptance criteria

- [x] The built Curl prints curl's exit 55 message for the command above.
- [x] A unit test pins it.
- [x] A direct connect that `--connect-timeout` ends still exits 28 as before, pinned by a test.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes
The HTTP handler's connect deadline replaced every connector result but an exit 28 one. It now also keeps exit 55 with
ngtcp2's handshake expiry, which a connector gives only inside a tunnel (ADR-1987). Built Curl against a silent
loopback proxy with `--connect-timeout 3`: exit 55 and curl 8.24.0's line, 3 runs of 3. Gates:
`Curl.Original.Protocol.Http.UnitLibrary` 100/100, 0 failing members, its consumer suites passed.

## Log

- 2026-12-26: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: eeb3d91e 2bb1c55e 67871a54 c271975f.
- 2026-12-27: Doing -> Done. CI run 52074121370 passed
