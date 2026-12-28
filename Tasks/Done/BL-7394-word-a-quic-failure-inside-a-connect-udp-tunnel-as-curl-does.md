---
id: BL-7394
title: Word a QUIC failure inside a CONNECT-UDP tunnel as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs]
requirement: none
created: 2026-12-25
completed: 2026-12-27
---
# BL-7394 — Word a QUIC failure inside a CONNECT-UDP tunnel as curl does

## Goal

When the HTTP/3 connect inside a CONNECT-UDP tunnel fails, Curl prints curl's message.

## Context

Measured by session lane 4 on 2026-12-25 on Linux beside BL-7332: curl 8.24.0 through an Envoy proxy that accepts the tunnel and then sends a capsule curl does not take gives exit 56, `curl: (56) Failure when receiving data from the peer`, with no `Failed to connect to` line. By its unit test, Curl gives `Failed to connect to <host>:<port> after N ms: Failure when receiving data from the peer` when the proxy closes the tunnel. A refused server certificate inside a working tunnel was not measured.

## Acceptance criteria

- [x] curl 8.24.0 is measured through a proxy whose tunnel works, for a refused certificate, a closed tunnel and a timeout.
- [x] Unit tests pin each message.
- [x] The built Curl prints curl's message for each.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Measured with curl 8.24.0 on Windows through a loopback CONNECT-UDP proxy (2026-12-26); the table is in ADR-1986.
Inside a tunnel `QuicDialer` now writes the failure's own words and no `QUIC connect to` or `Failed to connect to`
line, and a failed write to the tunnel is exit 55 `Send failure:` (before: exit 2 with .NET's own text). Also changed:
`QuicDialRequest.cs` (one property) and the tests. Built Curl against curl through the same proxy, matching: refused
certificate 60, reset tunnel 56, send failure 55, refused capsule 56, silent 55, silent with `-m 5` 28. Differing:
silent with `--connect-timeout 3`, curl 55, Curl 28 (the HTTP handler's deadline, outside this task: BL-7422), so the
third criterion is unticked. A cleanly closed tunnel differs on purpose (Known-Upstream-Curl-Defects). Gates:
Networking 100/100, 0 failing members. BL-7421 holds the `-v` line naming a refused capsule type.

Measured again after BL-7422 (2026-12-26): silent with `--connect-timeout 3` is now exit 55 with curl's line, so every
case above matches but the cleanly closed tunnel, which differs on purpose.

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 87064a92 1e413af4 6dbe281c c271975f.
- 2026-12-27: Doing -> Done. CI run 52070601719 passed
