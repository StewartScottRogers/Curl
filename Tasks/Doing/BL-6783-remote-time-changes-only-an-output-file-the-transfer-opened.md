---
id: BL-6783
title: --remote-time changes only an output file the transfer opened
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.OutputFileAttributes.cs, Hosts/Curl/Curl.Console.UnitTests]
requirement: none
created: 2026-12-16
completed:
---
# BL-6783 - --remote-time changes only an output file the transfer opened

## Goal

With -R, an existing output file keeps its modification time when the server answers 304 or the time condition is unmet, as curl 8.24.0 does.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fix: `tool_operate: only apply --remote-time to opened output files [331]`. Its cases test3041 (`-O -J -L -R` on a 304) and test3042 (`-O -J -R -z` with an unmet condition) carry a `<postcheck>` perl line that the harness skips, so the gap run cannot see the difference.

Measured with this repository's build: a 304 answer carrying `Last-Modified: Tue, 13 Jun 2000 12:10:00 GMT` to `curl -s -O -J -R http://127.0.0.1:PORT/existing.txt` leaves `existing.txt` (dated 2020-01-01) re-dated to 2000-06-13; upstream leaves it at 2020-01-01. Exit code 0 both ways.

## Acceptance criteria

- [ ] After `curl -s -O -R URL` against a server answering `304 Not Modified` with a `Last-Modified` header, the existing file keeps its time, and the same for `-z` with an unmet condition; shown by a unit test with a stand-in file system.
- [ ] A transfer that writes the file still gets the `Last-Modified` time with -R.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [ ] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: fdfb1b89 edf1b7da 095c3e65 b1ad44ec.
