---
id: BL-7558
title: End an --ssh-jump transfer when the jump host no longer answers the channel close
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/SshJump, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7558 — End an --ssh-jump transfer when the jump host no longer answers the channel close

## Goal

A transfer through `--ssh-jump` ends within a short bound once its data is done, however silent the jump host has gone.

## Context

Measured 2026-12-28 with OpenSSH behind a relay that drops everything after the body: with all 100000 bytes of an HTTP download received, Curl had not exited 115 s later, and with `-m 10` it exited 28. `SshJumpConnection.DisposeAsync` waits for the CHANNEL_CLOSE of the server without a limit. curl 8.24.0 hangs the same way for sftp and scp themselves, so those stay as they are.

## Acceptance criteria

- [x] A unit test on a fake clock shows a disposed jump connection with a silent jump host ending after 1 s when data was read after the last write, and 10 s when written data is unanswered.
- [x] Measured again with the program, the HTTP download ends within that bound, exit 0, with and without `-m`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- `SshJumpConnection` now waits 1 s for the server's CHANNEL_CLOSE, 10 s after unanswered writes (ADR-2031).
- Measured again: the download exits 0 about 1 s after the last byte, with no `-m`, `-m 10` and `-m 30`.
- Not changed, matching curl 8.24.0 (Windows build) behind the same silent relay: sftp and scp wait more than 110 s without `-m`; with `-m` sftp exits 28, and scp exits 28 when the cut beats the server's close.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 6c3310c5 96c0ab37 c271975f.
- 2026-12-28: Doing -> Done. CI run 52369837824 passed
