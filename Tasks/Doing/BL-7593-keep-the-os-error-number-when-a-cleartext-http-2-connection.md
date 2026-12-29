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
completed:
---
# BL-7593 — Keep the OS error number when a cleartext HTTP/2 connection is reset, and call only a silent server silent

## Goal

A reset on cleartext HTTP/2 gives curl's `-v` lines and `CURLINFO_OS_ERRNO`, whether or not the server has sent something before.

## Context

Found by the shift-end review (ADR-0710) of 3edc6eb562..d45e8b6375 on 2026-12-29 (error handling reviewer; the correctness reviewer saw the second point too), by reading. Both come from BL-7582 (4061acae72).

1. `ReportingResetOfASilentServerAsync` (`Http2Session.cs`, about line 627) throws without `OsErrno`, so `CURLINFO_OS_ERRNO` reads 0 instead of the reset's number (10054 on Windows).
2. `HasReceivedNothing` (`ReadAheadConnectionStream.cs`, about line 223) tests `end == 0`, which is also true once everything received was consumed. A server that sent frames and then resets takes the silent-server path: an extra `Send failure` line, and `left intact`. Exit 56 and the text stay right.

## Acceptance criteria

- [ ] `CURLINFO_OS_ERRNO` holds the reset's number in both cases; a unit test pins it.
- [ ] curl 8.24.0 is measured with a reset after SETTINGS, after HEADERS and in the middle of DATA, and Curl's `-v` lines, exit code and connection outcome are the same.
- [ ] `HasReceivedNothing` says what it does.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: a5823f1c 825c6feb 0fc328ce c271975f efc6e1b7.
