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
completed:
---
# BL-7394 — Word a QUIC failure inside a CONNECT-UDP tunnel as curl does

## Goal

When the HTTP/3 connect inside a CONNECT-UDP tunnel fails, Curl prints curl's message.

## Context

Measured by session lane 4 on 2026-12-25 on Linux beside BL-7332: curl 8.24.0 through an Envoy proxy that accepts the tunnel and then sends a capsule curl does not take gives exit 56, `curl: (56) Failure when receiving data from the peer`, with no `Failed to connect to` line. By its unit test, Curl gives `Failed to connect to <host>:<port> after N ms: Failure when receiving data from the peer` when the proxy closes the tunnel. A refused server certificate inside a working tunnel was not measured.

## Acceptance criteria

- [ ] curl 8.24.0 is measured through a proxy whose tunnel works, for a refused certificate, a closed tunnel and a timeout.
- [ ] Unit tests pin each message.
- [ ] The built Curl prints curl's message for each.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 87064a92 1e413af4 6dbe281c c271975f.
