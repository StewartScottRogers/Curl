---
id: BL-7522
title: Say 0 bytes received when -m ends an FTP download before RETR is answered
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7522 — Say 0 bytes received when -m ends an FTP download before RETR is answered

## Goal

An FTP download that -m ends while the RETR reply is still awaited fails with curl 8.24.0's message text.

## Context

Found while fixing BL-7494 with a loopback server that answers SIZE with 213 26 and RETR with junk, `-sS -m 3`. curl 8.24.0 (Windows and Linux) says `Operation timed out after N milliseconds with 0 bytes received`; Curl says `... with 0 out of 26 bytes received`. Not part of STD-574's acceptance check.

## Acceptance criteria

- [x] With RETR unanswered, -m ends the download with `with 0 bytes received`, pinned by a unit test in the FTP `.UnitTests` project.
- [x] A timeout after data has arrived keeps the message curl 8.24.0 gives, measured and pinned.
- [x] The FTP library stays inside the four quality gates and its fast tests pass.

## Notes

- Measured with curl 8.24.0 (Windows): RETR unanswered `with 0 bytes received`; after 150 `0 out of 26`; 5 bytes then stall `5 out of 26`. Curl equals each. The size is now named only once RETR is answered; the change is partly in `MaxTimeWatchdog` (Core), beyond `touches`.
- Commit 642e2c3e6e; CI run 52270308390 passed.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 8c1baeec 19da40f6 7666fc58.
- 2026-12-28: Doing -> Done. CI run 52273131629 passed
