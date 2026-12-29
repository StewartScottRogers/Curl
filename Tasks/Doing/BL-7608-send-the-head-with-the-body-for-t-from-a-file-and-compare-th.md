---
id: BL-7608
title: Send the head with the body for -T - from a file, and compare the TLS -v lines of uploads
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Hosts/Curl/Curl.Console]
requirement: none
created: 2026-12-29
completed:
---
# BL-7608 — Send the head with the body for -T - from a file, and compare the TLS -v lines of uploads

## Goal

`curl -T - <url> < file` puts the same bytes in its first write as curl 8.24.0, and the `-v` lines of an upload over TLS are compared with curl's.

## Context

Left over from BL-7602, whose Notes and ADR-2043 hold the measurements. The head waits for a body that is at hand, but standard input redirected from a file still counts as a stream that may be slow, so its head can go out alone. The plain HTTP `-v` and `--trace-ascii` lines of the measured uploads match; over TLS they were not compared.

## Acceptance criteria

- [ ] curl 8.24.0 is measured on Windows and Linux for `-T -` and `-d @-` with standard input from a file, from a pipe that is ready and from one that is slow, and Curl's first write is the same.
- [ ] The `-v` lines of the BL-7602 cases over TLS are compared, and each difference is fixed or named in Notes with its reason.
- [ ] Unit tests pin the first write.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 24f1f6b1 1ee09c8c 384f324f c271975f efc6e1b7.
