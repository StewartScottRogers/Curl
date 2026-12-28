---
id: BL-7547
title: Write curl's DNS cache line for a second tftp transfer
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/UdpDatagramConnector.cs]
requirement: none
created: 2026-12-28
completed:
---
# BL-7547 — Write curl's DNS cache line for a second tftp transfer

## Goal

`-v` shows `Hostname H was found in DNS cache` for a direct `tftp` transfer to a host and port the run has already resolved, as curl 8.24.0 does.

## Context

Found by session lane 6 on 2026-12-28 while measuring BL-7546, with a loopback TFTP server.

- Windows, `-v tftp://127.0.0.1:20711/ok` given two or three times, one after the other or with `-Z`: from the second transfer on, curl writes `* Hostname 127.0.0.1 was found in DNS cache` before `*   Trying ...`. Curl does not.
- Windows, the same with `localhost`: curl writes `* Hostname localhost was found in DNS cache` before `* Host localhost:20711 was resolved.` Curl does not.
- Linux, the numeric address: as on Windows. A repeat by `--retry` shows the line in curl too.
- Curl writes the line through a SOCKS proxy (BL-6136) and for a `--resolve` entry (`TftpTransferEvents.Resolved`).

Where the datagram connector's resolve is cached was not looked into; `touches` is a guess to be corrected.

## Acceptance criteria

- [ ] Each case in Context is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins the fix (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 53d2beac d85d3d1d c271975f.
