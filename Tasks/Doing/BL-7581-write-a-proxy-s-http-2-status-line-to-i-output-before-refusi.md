---
id: BL-7581
title: Write a proxy's HTTP/2 status line to -i output before refusing it
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests]
requirement: none
created: 2026-12-28
completed:
---
# BL-7581 — Write a proxy's HTTP/2 status line to -i output before refusing it

## Goal

When a proxy answers CONNECT with an HTTP/2 or HTTP/3 status line, `-i` output and `%{size_header}` are the same as curl 8.24.0's.

## Context

Found by lane 3 during BL-7572 and older than that task. A proxy answers CONNECT with an `HTTP/2` or `HTTP/3` status line: curl 8.24.0 and Curl both exit 8, but with `-i` curl also writes that line to stdout and counts it in `%{size_header}`. Curl does neither.

## Acceptance criteria

- [ ] Measured against curl 8.24.0 on Windows and Linux with `-i`, `-v`, `-D`, `--suppress-connect-headers` and `-w '%{size_header}'`: output, exit code and counts are the same.
- [ ] A test with a fake connection pins the written line and the count.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: eeb6b55e dbe0e5c7 c271975f efc6e1b7.
