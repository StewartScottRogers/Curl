---
id: BL-7623
title: Write a folded CONNECT status line whole, and read a long CONNECT reply in linear time
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ConnectReplyHeadOutput.cs]
requirement: none
created: 2026-12-29
completed:
---
# BL-7623 — Write a folded CONNECT status line whole, and read a long CONNECT reply in linear time

## Goal

Curl writes and reads every CONNECT reply head as curl 8.24.0 does, without the two faults BL-7619 brought in.

## Context

Found by the review before `v1.0.1` (2026-12-29) in `ConnectReplyHeadOutput.cs`. Neither fault is in `v1.0.0`.

1. The proxy answers `HTTP/1.1 200 OK\r\n folded\r\nX: y\r\n\r\n`. With `-D -` or `-i`, curl writes `HTTP/1.1 200 OK folded`; Curl writes `HTTP/1.1 200 OK` and then `olded`. The status line goes out early, and `WriteRestAsync` skips that many bytes of the unfolded head, whose bytes have moved.
2. Without `-i` or `-D`, `WriteStatusLineAsync` runs again for every byte, because `_writtenBytes` is never raised when the output is null. A head of 289,009 bytes takes about 11 s instead of 0.3 s.
3. Minor: with `-i -v --stderr -` curl alternates each `< ` line with its header line. Curl writes the status line before its `< ` line.

## Acceptance criteria

- [ ] A folded status line, and a folded later line, give curl's bytes under `-D -` and `-i`; a unit test pins each.
- [ ] A test shows that the work for a long head grows in step with its length, with and without a header output, by counting and not by the clock.
- [ ] BL-7619's exit 23 on a closed `-D -` still matches curl's.
- [ ] The libcurl header callback and a CONNECT-UDP tunnel are tested with a folded head too.
- [ ] Point 3 matches curl, or Notes say why it stays.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 915e91ee 482c96b2 5674a5dd 60e95399 1a25ee1f c271975f efc6e1b7.
