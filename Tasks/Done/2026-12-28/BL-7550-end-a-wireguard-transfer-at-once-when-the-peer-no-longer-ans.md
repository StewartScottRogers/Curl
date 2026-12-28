---
id: BL-7550
title: End a --wireguard transfer at once when the peer no longer answers the close
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/WireGuard, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7550 — End a --wireguard transfer at once when the peer no longer answers the close

## Goal

A transfer over `--wireguard` ends within a short bound once its data is done, however silent the peer has gone.

## Context

Measured 2026-12-28 at `0dddbc8c7b` with a real peer (wireproxy) behind a relay that drops everything after the body: all 1000 bytes arrived and Curl exited 210.7 s later; with `-m 30` it exited 28 at 30 s although it had all the data. `TcpConnection.DisposeAsync` waits for the FIN's acknowledgement until the tunnel fails.

## Acceptance criteria

- [x] A unit test on a fake clock shows a disposed connection with a silent peer ending after a short bound, having sent its FIN.
- [x] Data sent and not yet acknowledged is still retransmitted while the peer acknowledges some of it, and given up after a bounded time without progress.
- [x] Measured again with the program, the transfer with all its data ends within that bound, exit 0.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Cause: `TcpConnection.DisposeAsync` waited for every acknowledgement until the tunnel failed. It now waits 1 s for the FIN alone, and 10 s without progress for data (ADR-2029).
- Measured again with the same relay: the transfer with all its data exits 0 about 1.1 s after the last byte, with and without `-m 30`; a `-m 8` transfer cut mid-body exits 28 at 8.0 s.
- Gates: 0 failing members. CI run 52334310114 passed on its second attempt; the first failed one Windows loopback TLS test in Networking, which this change does not touch.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 00c4a9bf e82ff163 567c9f38 c271975f.
- 2026-12-28: Doing -> Done. CI run 52347286954 passed
