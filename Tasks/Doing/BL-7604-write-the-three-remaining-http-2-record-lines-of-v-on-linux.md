---
id: BL-7604
title: Write the three remaining HTTP/2 record lines of -v on Linux as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-29
completed:
---
# BL-7604 — Write the three remaining HTTP/2 record lines of -v on Linux as curl does

## Goal

Over HTTP/2 with the OpenSSL build, Curl's `[5 bytes data]` lines under `-v` have curl 8.24.0's direction, number and place.

## Context

Left over from BL-7597, whose Notes hold the measurements; exit codes, output bytes and all other `-v` lines match.

1. After the response head curl writes `}` and Curl `{`, also on a clean close.
2. After a reset curl writes a `}` line before `Send failure`; Curl writes it last, after `curl: (56)`.
3. After a close Curl writes one `{` line too many before `Failed receiving HTTP2 data`.

## Acceptance criteria

- [ ] The three cases are measured again with curl 8.24.0's OpenSSL build on Linux, and Curl's lines are the same.
- [ ] The BL-7597 cases still match on Windows and Linux.
- [ ] Unit tests pin each line.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 173fdd23 cdd11225 011db2b0 c271975f efc6e1b7.
