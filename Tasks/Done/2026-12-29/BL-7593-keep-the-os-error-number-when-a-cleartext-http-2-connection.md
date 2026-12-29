---
id: BL-7593
title: Keep the OS error number when a cleartext HTTP/2 connection is reset, and call only a silent server silent
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7593 — Keep the OS error number when a cleartext HTTP/2 connection is reset, and call only a silent server silent

## Goal

A reset on cleartext HTTP/2 gives curl's `-v` lines and `CURLINFO_OS_ERRNO`, whether or not the server has sent something before.

## Context

Found by the shift-end review (ADR-0710) of 3edc6eb562..d45e8b6375 on 2026-12-29 (error handling reviewer; the correctness reviewer saw the second point too), by reading. Both come from BL-7582 (4061acae72).

1. `ReportingResetOfASilentServerAsync` (`Http2Session.cs`, about line 627) throws without `OsErrno`, so `CURLINFO_OS_ERRNO` reads 0 instead of the reset's number (10054 on Windows).
2. `HasReceivedNothing` (`ReadAheadConnectionStream.cs`, about line 223) tests `end == 0`, which is also true once everything received was consumed. A server that sent frames and then resets takes the silent-server path: an extra `Send failure` line, and `left intact`. Exit 56 and the text stay right.

## Acceptance criteria

- [x] `CURLINFO_OS_ERRNO` holds the reset's number in both cases; a unit test pins it.
- [x] curl 8.24.0 is measured with a reset after SETTINGS, after HEADERS and in the middle of DATA, and Curl's `-v` lines, exit code and connection outcome are the same.
- [x] `HasReceivedNothing` says what it does.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured 2026-12-29 against curl 8.24.0, 10 runs a case, `--http2-prior-knowledge` at a loopback server that reads the
request (or not: `connect-*`) and then resets after: nothing, SETTINGS, HEADERS, a whole DATA frame, or half of one.

- curl writes the same lines in every case: `Recv failure`, `Failed receiving HTTP2 data: 56(...)`, `Send failure`,
  `left intact`, exit 56. So the silent-server condition was wrong, and `HasReceivedNothing` is removed, not renamed.
- Half a DATA frame: curl writes the bytes that arrived before the failure. Curl did not; `ReadAheadConnectionStream`
  now ends the cut frame first, as a close does, and throws the reset on the next read. Plain sockets only; TLS was not measured.
- After the change, Curl's lines match curl's in every case but `connect-silent` (reset at once, nothing sent), which
  is not one of this task's cases: curl gave 56 or 55 by race, Curl gave 55 ten times out of ten.
- BL-7569 and BL-7582 cases: unchanged, except that `connect-reset` under load gave Curl 16 x12, 55 x8 and curl
  16 x17, 55 x2, 56 x1 (20 runs). It is a race between the answer and the reset; this change does not touch writes.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: a5823f1c 825c6feb 0fc328ce c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52505548040 passed
