---
id: BL-7547
title: End a --wireguard transfer at once when the peer no longer answers the close
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/WireGuard, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-28
completed:
---
# BL-7547 — End a --wireguard transfer at once when the peer no longer answers the close

## Goal

A transfer over `--wireguard` ends within a short bound once its data is done, however silent the peer has gone.

## Context

Measured 2026-12-28 at `0dddbc8c7b` with a real peer (wireproxy) behind a relay that drops everything after the body: all 1000 bytes arrived and Curl exited 210.7 s later; with `-m 30` it exited 28 at 30 s although it had all the data. `TcpConnection.DisposeAsync` waits for the FIN's acknowledgement until the tunnel fails.

## Acceptance criteria

- [ ] A unit test on a fake clock shows a disposed connection with a silent peer ending after a short bound, having sent its FIN.
- [ ] Data sent and not yet acknowledged is still retransmitted while the peer acknowledges some of it, and given up after a bounded time without progress.
- [ ] Measured again with the program, the transfer with all its data ends within that bound, exit 0.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 00c4a9bf e82ff163 567c9f38 c271975f.
