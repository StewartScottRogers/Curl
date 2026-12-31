---
id: BL-7637
title: Write and count the header line that crosses a CONNECT reply's total size limit, as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs]
requirement: none
created: 2026-12-29
completed: 2026-12-30
---
# BL-7637 — Write and count the header line that crosses a CONNECT reply's total size limit, as curl does

## Goal

A CONNECT reply over the 307200-byte total limit writes and counts what curl 8.24.0 does.

## Context

Found beside BL-7632. Measured 2026-12-29, curl 8.24.0 Windows build (Linux not measured), `-p -D file`: a status line, 307 lines of 1000 bytes, then `Y: a` and either a continuation or a line of 300 bytes that crosses the limit. curl writes the crossing line and counts it (`%{size_header} %{num_headers}` `307324 308` and `307328 309`); Curl stops before it (`307023 308`) for both. With the continuation, the message says `307324` in curl and `307326` in Curl. See `HttpProxyTunnel.ReplyEndingTheHead`.

## Acceptance criteria

- [x] - [ ] Both cases are measured with curl 8.24.0 on Windows and Linux, and Curl's exit code, `-D` output, write-outs and stderr are the same; a unit test pins each.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Commit "fix(networking): BL-7636 BL-7637" (no ADR: it matches curl). Measured 2026-12-29, curl 8.24.0 Windows and Linux: the
limit counts the lines taken, unfolded, so the crossing line (or empty line) is written and counted: 307322 for `Y: a` plus
a 301-byte continuation (the task's 307324 was the bytes as read for another length), 307328/309 for a 305-byte line.
A crossing line with no colon or a NUL is refused for that first (exit 43 / 8), which Curl also got wrong, and a reset
before the line is taken is `Recv failure`. Cause: the check ran on the raw bytes at each line end, before the other
refusals (`ConnectReplyHeadSize`). All cases matched curl on both platforms (exit, `-D` size, write-outs, stderr; `-v` on
Windows for four of them). Networking.UnitTests 8546 passed, 0 failing members in the gates.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: c098423d c271975f efc6e1b7.
- 2026-12-30: Doing -> Done. CI run 52703436527 passed
