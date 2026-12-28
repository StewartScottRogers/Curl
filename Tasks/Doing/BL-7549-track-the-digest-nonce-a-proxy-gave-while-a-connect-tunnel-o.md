---
id: BL-7549
title: Track the Digest nonce a proxy gave while a CONNECT tunnel opens
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.ProxyChallenge.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ConnectTunnelVerboseLines.cs]
requirement: none
created: 2026-12-28
completed:
---
# BL-7549 — Track the Digest nonce a proxy gave while a CONNECT tunnel opens

## Goal

A CONNECT proxy that asks for Digest, then Basic, then Digest again is answered as curl 8.24.0 answers it, and a timed-out silent upload ends with curl's words.

## Context

Found by session lane 3 on 2026-12-28 during BL-7542 and BL-7448, measured with curl 8.24.0 on Windows and Linux.

- `-p --proxy-anyauth -U u:p`, and 407 replies that offer Digest, then Basic, then Digest. With `stale=true` in the last one curl answers it with Digest and the tunnel opens; Curl ends with exit 7. Without it both end with exit 7, but curl's `-v` first writes `Digest authentication problem, ignoring.` and Curl's does not. For a forward proxy this is done (ADR-2024); the tunnel code looks only at the answer sent last.
- Linux only (Windows not measured): `-m 3 -T -` or `-T .` from a pipe that gives two bytes and then nothing for 5 s. Both exit with 28; curl writes `Timeout was reached`, Curl `Operation timed out after N milliseconds with 0 bytes received`. This one is in the HTTP or engine library, not in the `touches`.

## Acceptance criteria

- [ ] Each behaviour above is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins each fix (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 702988af 93ec4497 c271975f.
